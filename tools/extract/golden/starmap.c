/*
 * Attack on Crateris: record UQM's star map driven by keys (pstarmap.c's
 * StarMap: the cursor, the zoom and origin, the snap to a star, the
 * readout, the fuel needed, the autopilot, and the star search with
 * getchar.c's DoTextEntry), for the C# port (docs/plans/stage-6.md, 6b
 * item 3); and the spheres' walk as the map opens (UpdateMap), 6b item 4;
 * and, built with RECORD_DRAW, what the map draws (DrawStarMap, the
 * cursor, the flashing place, the walk's redraws), 6b item 5.
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 *
 * Built by tools/extract/golden_uqm.py against the UQM 0.8.0 source. It
 * includes UQM's planets/pstarmap.c (its statics are the map: cursorLoc,
 * mapOrigin, zoomLevel) and is linked with UQM's real gameinp.c (the
 * menu keys' repeat: UpdateInputState, SetMenuRepeatDelay, FlushInput),
 * getchar.c (DoTextEntry), starmap.c (FindStar, GetClusterName),
 * plandata.c (the stars), globdata.c (the game state), libs/math/sqrt.c
 * and libs/strings/unicode.c. This program's own, standing in for what
 * the map's model doesn't need: the drawing (nothing is drawn but with
 * RECORD_DRAW, which records the calls and keeps the contexts; the
 * spheres' queue is empty unless the input gives fleets, so UpdateMap
 * mostly only flushes the keys), the
 * sounds (recorded), the SIS boxes (DrawHyperCoords, DrawSISMessageEx and
 * DrawStatusMessage record their words; DrawSISMessageEx's width check is
 * sis.c's, over font.c's TextRect, copied, with the tiny font's
 * characters' metrics read from the content), the string tables (the
 * game strings and the joystick alphabet, read from the content), the
 * clock and the input below.
 *
 * The clock and the input. UQM's input layer (libs/input/sdl, SDL2 as
 * UQM 0.8.0 builds by default) stands in as: each menu key a counter of
 * the keys holding it with a frame-start bit (vcontrol.c's), so a key
 * pressed and let go between two turns still counts in the next one;
 * TFB_ResetControls, EnterCharacterMode and ExitCharacterMode zero them
 * (a key held then counts again only once pressed again); the text typed
 * goes to a character buffer (SDL2's text input). The clock only moves
 * as the steps say and as the map sleeps (SleepThread, SleepThreadUntil).
 * DoInput is the linker's --wrap of UQM's: each turn of its loop takes
 * the next step, at the step's time; a step that comes while the map is
 * still sleeping (the clock past its time) has its keys taken and no turn
 * (the map was asleep), as a frame of the port's view does.
 *
 * Input (stdin), one item per line:
 *   the game strings: their count, then each in hex ("-" empty);
 *   the joystick alphabet's three strings (text.joyalpha), in hex;
 *   the tiny font's characters: "CHAR:DISPWIDTH:DISPHEIGHT:HOTY ...";
 *   the place: "ACTIVITY X Y AX AY SIDE PORTAL": ACTIVITY 0 hyperspace
 *     (the ship at universe X, Y), 1 a system (the star at X, Y:
 *     CurStarDescPtr); the autopilot AX, AY (-1 -1 none); SIDE
 *     ARILOU_SPACE_SIDE (0 hyperspace, 3 QuasiSpace); PORTAL ARILOU_SPACE;
 *   optionally (6b item 4) "fleets N" and N lines "KS KX KY AS AX AY":
 *     avail_race_q's fleets in order, each's known_strength, known_loc,
 *     actual_strength and loc (its race_strings a label of its own); and
 *     "anykey A-B,C-D,...": AnyButtonPress (wrapped) answers TRUE at its
 *     calls A to B, C to D (counted from 1), FALSE at the others;
 *   the steps, a line each: "open T EVENTS" the map opens (StarMap
 *     called) at time T (ticks); "turn T EVENTS" a frame at T; "abort T"
 *     CHECK_ABORT set at T, and a turn then; EVENTS space-separated:
 *     +MASK a key goes down, -MASK one comes up, =MASK one pressed and let
 *     go, MASK the menu keys it's bound to (bit i KEY_MENU_UP + i);
 *     c:HEX a character typed (UniChar, hex);
 *   "end".
 *
 *   optionally (6b item 5) "fuel N": GLOBAL_SIS (FuelOnBoard); and
 *     "miscdata COUNT HX HY W H": graphics.miscdata's frame count and its
 *     frame 48's (the cursor's) hot spot and size (GetFrameRect);
 *
 * Output: a JSON line {"ship": [x, y]} (the ship's universe place as the
 * map has it), then one JSON line a step: {"skipped": true if no turn
 * came of it, "open", "search", "cursor", "origin", "zoom", "autopilot"
 * (null none), "title" (hex, null none drawn), "msg" ([hex, CurPos,
 * ExPos, flags], null none or NULL drawn), "msgflash" (the message box
 * flashing: DSME_SETFR drawn, DSME_CLEARFR even refused; off at the
 * opening), "status" (hex, null), "entry"
 * ([hex, CursorPos, JoystickMode] while searching, else null), "sounds"
 * (["move"|"success"|"failure"|"invoked", ...], played from the step
 * until the next), "clock" (the time when the next step was asked for)},
 * as things stand when the next step is asked for (or the map has closed).
 * With fleets, a last JSON line {"walk": [...], "checks": N}: each
 * DrawStarMap from StarMap's call (UpdateMap's, then StarMap's own whole
 * draw, the last) as {"checks": AnyButtonPress's calls before it, "clip":
 * whether it's RepairMap's (a clip rectangle), "white": the fleet drawn
 * white (its index; null none), "known": each fleet's [known_strength,
 * known_loc.x, known_loc.y]}; N AnyButtonPress's calls in all.
 *
 * RECORD_DRAW: each step's line also has "draw", the drawing calls made
 * from when the step was taken until the next was asked for (the open
 * step's: the walk's redraws, the opening's map and cursor), in the
 * screen's coordinates as golden/screens.c records them (CLIP the
 * context's clip rectangle): ["s", resource, frame, x, y, CLIP]
 * DrawStamp (x, y its origin: the hot spot's place), ["f", resource,
 * frame, x, y, r, g, b, CLIP] DrawFilledStamp, ["r", x, y, w, h, r, g, b,
 * CLIP] DrawFilledRectangle, ["p", x, y, r, g, b, CLIP] DrawPoint, ["c",
 * x, y, w, h, r, g, b, CLIP] ClearDrawable (the clip rectangle in the
 * background colour), ["t", font, x, y, align, count, text, r, g, b,
 * effect, CLIP] font_DrawText, ["oval", x, y, w, h, off, r, g, b, CLIP]
 * DrawOval (oval.c isn't linked: its pixels are golden/ovals.c's),
 * ["foval", x, y, w, h, r, g, b, CLIP] DrawFilledOval, ["k", x, y, w, h]
 * LoadIntoExtraScreen, ["x", x, y, w, h] scan.c's RepairBackRect's
 * DrawFromExtraScreen (its rectangle moved to the screen and its top
 * rounded down to even, as RepairBackRect does); and ["{"] and ["}"]
 * round each DrawStarMap's calls (from its ClearDrawable to its
 * UnbatchGraphics). The contexts' clip rectangles and the screen's origin
 * (SetContextOrigin: DrawStarMap's repair keeps the drawing where it was)
 * are kept as UQM's; only the space context is drawn in.
 */

#include "planets/pstarmap.c"
#include "libs/log.h"
#include "istrtab.h"   /* JOYSTICK_ALPHA_STRTAB */

#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#define MAX_DELTAS 100   /* libs/graphics/font.h's */
#define START_BIT 0x10000   /* vcontrol.h's VCONTROL_STARTBIT */
#define COUNT_MASK 0x0FFFF
#define KBDBUFSIZE (1 << 8)
#define MAX_STEPS 4096

extern STAR_DESC starmap_array[];
static int in_map;   /* StarMap is running */

/* What the screens and the game hold that the map reads. */
volatile int GameActive = 1;
STRING GameStrings;
FRAME MiscDataFrame;
FONT TinyFont;
SOUND MenuSounds;
CONTEXT SpaceContext, StatusContext, OffScreenContext, ScreenContext;
FRAME Screen;
int ScreenWidth = 320, ScreenHeight = 240;   /* SPACE_WIDTH: the map's display, the log units */

/* ------------------------------------------------------------ the clock */

static TimeCount now;

TimeCount GetTimeCounter (void) { return now; }
void SleepThread (TimePeriod d) { now += d; }
void SleepThreadUntil (TimeCount t) { if (t > now) now = t; }
void TaskSwitch (void) {}
void Async_process (void) {}

/* ------------------------------------------------------------ the input layer */

static UniChar kbdbuf[KBDBUFSIZE];
static int kbdhead, kbdtail;
static UniChar lastchar;

static void
key_down (int mask)
{
	int i;
	for (i = 0; KEY_MENU_UP + i <= KEY_MENU_NEXT; ++i)
		if (mask & (1 << i))
			ImmediateInputState.menu[KEY_MENU_UP + i] =
					(ImmediateInputState.menu[KEY_MENU_UP + i] + 1) | START_BIT;
}

static void
key_up (int mask)
{
	int i;
	for (i = 0; KEY_MENU_UP + i <= KEY_MENU_NEXT; ++i)
	{
		int v = ImmediateInputState.menu[KEY_MENU_UP + i] & COUNT_MASK;
		if ((mask & (1 << i)) && v > 0)
			ImmediateInputState.menu[KEY_MENU_UP + i] = (v - 1)
					| (ImmediateInputState.menu[KEY_MENU_UP + i] & START_BIT);
	}
}

static void
type_char (UniChar c)
{
	int newtail = (kbdtail + 1) & (KBDBUFSIZE - 1);
	if (newtail != kbdhead)
	{
		kbdbuf[kbdtail] = c;
		kbdtail = newtail;
		lastchar = c;
	}
}

static void
reset_input (void)   /* VControl_ResetInput */
{
	memset ((void *) &ImmediateInputState, 0, sizeof ImmediateInputState);
}

void
TFB_ResetControls (void)
{
	reset_input ();
	kbdhead = kbdtail = 0;
	lastchar = 0;
}

void
BeginInputFrame (void)
{
	int i;
	for (i = 0; i < NUM_MENU_KEYS; ++i)
		ImmediateInputState.menu[i] &= COUNT_MASK;
}

void
EnterCharacterMode (void)
{
	kbdhead = kbdtail = 0;
	lastchar = 0;
	reset_input ();
}

void
ExitCharacterMode (void)
{
	reset_input ();
	kbdhead = kbdtail = 0;
	lastchar = 0;
}

UniChar
GetNextCharacter (void)
{
	UniChar c;
	if (kbdhead == kbdtail)
		return 0;
	c = kbdbuf[kbdhead];
	kbdhead = (kbdhead + 1) & (KBDBUFSIZE - 1);
	return c;
}

UniChar GetLastCharacter (void) { return lastchar; }

/* ------------------------------------------------------------ the fleets */

#define MAX_FLEETS 32
#define RACE_BASE 0x40000   /* a fleet's race_strings: RACE_BASE + 16 * its index */
static FLEET_INFO fleets[MAX_FLEETS];
static int n_fleets = -1;   /* -1: no fleets given */
static char race_label[MAX_FLEETS][16];
static int key_from[64], key_to[64], n_key_ranges;
static unsigned long fuel_on_board;
static int misc_count = 256, cursor_hx, cursor_hy, cursor_w = 1, cursor_h = 1;

/* What the walk drew (6b item 4): from StarMap's call until its first
 * LoadIntoExtraScreen (after its own whole draw, which ends UpdateMap's). */
static int walking, checks, clip_depth, cur_white, oval_white;
static int draw_open, draw_checks, draw_clip, draw_white;
static int draw_known[MAX_FLEETS][3];
static char walk_buf[1 << 22];
static size_t walk_len;

static void
flush_draw (void)
{
	int i;
	if (!draw_open)
		return;
	draw_open = 0;
	walk_len += snprintf (walk_buf + walk_len, sizeof walk_buf - walk_len,
			"%s{\"checks\": %d, \"clip\": %s, \"white\": ", walk_len ? ", " : "",
			draw_checks, draw_clip ? "true" : "false");
	if (draw_white >= 0)
		walk_len += snprintf (walk_buf + walk_len, sizeof walk_buf - walk_len, "%d", draw_white);
	else
		walk_len += snprintf (walk_buf + walk_len, sizeof walk_buf - walk_len, "null");
	walk_len += snprintf (walk_buf + walk_len, sizeof walk_buf - walk_len, ", \"known\": [");
	for (i = 0; i < n_fleets; ++i)
		walk_len += snprintf (walk_buf + walk_len, sizeof walk_buf - walk_len, "%s[%d, %d, %d]", i ? ", " : "",
				draw_known[i][0], draw_known[i][1], draw_known[i][2]);
	walk_len += snprintf (walk_buf + walk_len, sizeof walk_buf - walk_len, "]}");
	if (walk_len >= sizeof walk_buf - 1)
	{
		fprintf (stderr, "the walk's record is too long\n");
		exit (2);
	}
}

/* gameinp.c's, wrapped: the input's answer at this call. */
BOOLEAN
__wrap_AnyButtonPress (BOOLEAN CheckSpecial)
{
	int i;
	(void) CheckSpecial;
	flush_draw ();
	++checks;
	for (i = 0; i < n_key_ranges; ++i)
		if (checks >= key_from[i] && checks <= key_to[i])
			return TRUE;
	return FALSE;
}

/* ------------------------------------------------------------ strings */

#define GAME_TABLE ((STRING_TABLE) 1)
#define JOY_TABLE ((STRING_TABLE) 2)
#define GAME_BASE 0x10000
#define JOY_BASE 0x20000
static char **game;
static int game_n;
static char joy[3][1024];

STRING_TABLE
LoadStringTableInstance (RESOURCE res)
{
	return !strcmp (res, JOYSTICK_ALPHA_STRTAB) ? JOY_TABLE : 0;
}

STRING CaptureStringTable (STRING_TABLE t) { return (STRING) t; }
BOOLEAN DestroyStringTable (STRING_TABLE t) { (void) t; return TRUE; }
STRING_TABLE ReleaseStringTable (STRING s) { (void) s; return 0; }

STRING
SetAbsStringTableIndex (STRING t, COUNT i)
{
	if ((STRING_TABLE) t == JOY_TABLE)
		return (STRING) (intptr_t) (JOY_BASE + i);
	if ((intptr_t) t >= RACE_BASE)
		return (STRING) (intptr_t) ((intptr_t) t + i);
	return (STRING) (intptr_t) (GAME_BASE + i);
}

STRINGPTR
GetStringAddress (STRING s)
{
	intptr_t i = (intptr_t) s;
	if (i >= RACE_BASE && i < RACE_BASE + 16 * MAX_FLEETS)
		return race_label[(i - RACE_BASE) / 16];
	if (i >= JOY_BASE && i < JOY_BASE + 3)
		return joy[i - JOY_BASE];
	if (i >= GAME_BASE && i < GAME_BASE + game_n)
		return game[i - GAME_BASE];
	return 0;
}

COUNT GetStringLength (STRING s) { STRINGPTR p = GetStringAddress (s); return p ? (COUNT) strlen (p) : 0; }

/* ------------------------------------------------------------ the tiny font */

struct glyph { int dw, dh, hy, known; };
static struct glyph tiny_glyphs[0x10000];

/* font.c's TextRect, as UQM 0.8.0 has it, over the tiny font's characters' metrics. */
BOOLEAN
TextRect (TEXT *lpText, RECT *pRect, BYTE *pdelta)
{
	BYTE char_delta_array[MAX_DELTAS];
	struct glyph *FontPtr = tiny_glyphs;

	if (lpText->CharCount != 0)
	{
		COORD top_y, bot_y;
		SIZE width;
		UniChar next_ch = 0;
		const char *pStr;
		COUNT num_chars;

		num_chars = lpText->CharCount;
		if (pdelta == 0)
		{
			pdelta = char_delta_array;
			if (num_chars > MAX_DELTAS)
			{
				num_chars = MAX_DELTAS;
				lpText->CharCount = MAX_DELTAS;
			}
		}

		top_y = 0;
		bot_y = 0;
		width = 0;
		pStr = lpText->pStr;
		if (num_chars > 0)
		{
			next_ch = getCharFromString ((const unsigned char **) &pStr);
			if (next_ch == '\0')
				num_chars = 0;
		}
		while (num_chars--)
		{
			UniChar ch;
			SIZE last_width;
			struct glyph *charFrame;

			last_width = width;

			ch = next_ch;
			if (num_chars > 0)
			{
				next_ch = getCharFromString ((const unsigned char **) &pStr);
				if (next_ch == '\0')
				{
					lpText->CharCount -= num_chars;
					num_chars = 0;
				}
			}

			charFrame = FontPtr[ch].known ? &FontPtr[ch] : NULL;
			if (charFrame != NULL && charFrame->dw)
			{
				COORD y;

				y = -charFrame->hy;
				if (y < top_y)
					top_y = y;
				y += charFrame->dh;
				if (y > bot_y)
					bot_y = y;

				width += charFrame->dw;
			}

			*pdelta++ = (BYTE)(width - last_width);
		}

		if (width > 0 && (bot_y -= top_y) > 0)
		{
			/* subtract off default character spacing */
			if (pdelta[-1] > 0)
			{
				--pdelta[-1];
				--width;
			}

			if (lpText->align == ALIGN_LEFT)
				pRect->corner.x = 0;
			else if (lpText->align == ALIGN_CENTER)
				pRect->corner.x = -(width >> 1);
			else
				pRect->corner.x = -width;
			pRect->corner.y = top_y;
			pRect->extent.width = width;
			pRect->extent.height = bot_y;

			pRect->corner.x += lpText->baseline.x;
			pRect->corner.y += lpText->baseline.y;

			return (TRUE);
		}
	}

	pRect->corner = lpText->baseline;
	pRect->extent.width = 0;
	pRect->extent.height = 0;

	return (FALSE);
}

/* ------------------------------------------------------------ the SIS boxes: their words */

static char title[256];
static int title_set;
static char msg[1024];
static int msg_set, msg_cur, msg_ex, msg_flags;
static int msg_flash;   /* the message box's flashing (SetFlashRect on it): DSME_SETFR and DSME_CLEARFR */
static char status[256];
static int status_set;

void
DrawHyperCoords (POINT universe)
{
	snprintf (title, sizeof title, "%03u.%01u : %03u.%01u",
			universe.x / 10, universe.x % 10,
			universe.y / 10, universe.y % 10);
	title_set = 1;
}

/* sis.c's: NULL draws the activity's own message; the editing state
 * (a cursor or a matched part) refuses a text too wide for the box. */
BOOLEAN
DrawSISMessageEx (const UNICODE *pStr, SIZE CurPos, SIZE ExPos, COUNT flags)
{
	if (flags & DSME_CLEARFR)
		msg_flash = 0;   /* sis.c:240-241: before the width check, so a refused text clears it too */
	if (pStr == 0)
	{
		msg_set = 0;
		return TRUE;
	}
	if (CurPos >= 0 || ExPos >= 0)
	{
		TEXT t;
		RECT text_r;
		BYTE char_deltas[1024];

		t.baseline.x = 3;
		t.baseline.y = SIS_MESSAGE_HEIGHT - 2;
		t.align = ALIGN_LEFT;
		t.pStr = pStr;
		t.CharCount = (COUNT)~0;
		TextRect (&t, &text_r, char_deltas);
		if (text_r.extent.width + t.baseline.x + 2 >= SIS_MESSAGE_WIDTH)
			return FALSE;
	}
	snprintf (msg, sizeof msg, "%s", pStr);
	msg_cur = CurPos;
	msg_ex = ExPos;
	msg_flags = flags;
	msg_set = 1;
	if (flags & DSME_SETFR)
		msg_flash = 1;   /* sis.c:330-335, once drawn */
	return TRUE;
}

void DrawSISMessage (const UNICODE *pStr) { DrawSISMessageEx (pStr, -1, -1, DSME_NONE); }

void
DrawStatusMessage (const UNICODE *pStr)
{
	if (pStr == 0)
		status_set = 0;
	else
	{
		snprintf (status, sizeof status, "%s", pStr);
		status_set = 1;
	}
}

/* ------------------------------------------------------------ sounds */

static char sounds[4096];

static void
sound (const char *name)
{
	size_t n = strlen (sounds);
	snprintf (sounds + n, sizeof sounds - n, "%s\"%s\"", n ? ", " : "", name);
}

void
PlayMenuSound (MENU_SOUND_EFFECT S)
{
	static const char *names[] = { "move", "success", "failure", "invoked" };
	sound (names[S]);
}

/* ------------------------------------------------------------ drawing */

/* What the walk records (6b item 4) is kept in both builds: the fleet drawn
 * white (DrawOval's colour, then its label), DrawStarMap's start
 * (ClearDrawable) and the walk's end (LoadIntoExtraScreen). Without
 * RECORD_DRAW nothing else is drawn; with it every call is recorded. */

#ifdef RECORD_DRAW
#define FRAME_BASE 0x100000   /* graphics.miscdata's frame i: FRAME_BASE + i */
static int frame_of (FRAME f) { return (int) ((intptr_t) f - FRAME_BASE); }
static FRAME frame_at (int i) { return (FRAME) (intptr_t) (FRAME_BASE + i); }

struct ctx { int clipped; RECT clip; Color fg, bg; };
static struct ctx contexts[4];
static struct ctx *cur_ctx = &contexts[0];
static POINT hot;   /* the screen frame's hot spot: SetContextOrigin's */

static char *drawn;
static size_t drawn_len, drawn_cap;

static void
draw_emit (const char *s)
{
	size_t n = strlen (s);
	if (drawn_len + n + 3 > drawn_cap)
	{
		drawn_cap = (drawn_len + n + 3) * 2;
		drawn = realloc (drawn, drawn_cap);
	}
	if (drawn_len)
	{
		drawn[drawn_len++] = ',';
		drawn[drawn_len++] = ' ';
	}
	memcpy (drawn + drawn_len, s, n + 1);
	drawn_len += n;
}

static void
clip_of (RECT *r)
{
	if (cur_ctx->clipped)
		*r = cur_ctx->clip;
	else
	{
		r->corner.x = r->corner.y = 0;
		r->extent.width = ScreenWidth;
		r->extent.height = ScreenHeight;
	}
}

static const char *
clip4 (void)
{
	static char b[64];
	RECT r;
	clip_of (&r);
	snprintf (b, sizeof b, "%d, %d, %d, %d", r.corner.x, r.corner.y, r.extent.width, r.extent.height);
	return b;
}

/* The drawing's origin on the screen: the clip rectangle's corner and the hot spot (GetContextValidRect). */
static int ox (void) { return (cur_ctx->clipped ? cur_ctx->clip.corner.x : 0) + hot.x; }
static int oy (void) { return (cur_ctx->clipped ? cur_ctx->clip.corner.y : 0) + hot.y; }
static int in_group;
#endif

CONTEXT
SetContext (CONTEXT c)
{
#ifdef RECORD_DRAW
	CONTEXT old = (CONTEXT) (intptr_t) (cur_ctx - contexts + 1);
	if (c)
		cur_ctx = &contexts[(intptr_t) c - 1];
	return old;
#else
	(void) c;
	return 0;
#endif
}

Color
SetContextForeGroundColor (Color c)
{
	Color w = WHITE_COLOR;
	cur_white = c.r == w.r && c.g == w.g && c.b == w.b && c.a == w.a;
#ifdef RECORD_DRAW
	{
		Color old = cur_ctx->fg;
		cur_ctx->fg = c;
		return old;
	}
#else
	return c;
#endif
}

Color
SetContextBackGroundColor (Color c)
{
#ifdef RECORD_DRAW
	Color old = cur_ctx->bg;
	cur_ctx->bg = c;
	return old;
#else
	return c;
#endif
}

BOOLEAN
SetContextClipRect (RECT *r)
{
	++clip_depth;
#ifdef RECORD_DRAW
	if (r)
	{
		cur_ctx->clipped = 1;
		cur_ctx->clip = *r;
	}
	else
		cur_ctx->clipped = 0;
#else
	(void) r;
#endif
	return TRUE;
}

BOOLEAN
GetContextClipRect (RECT *r)
{
#ifdef RECORD_DRAW
	clip_of (r);
	return cur_ctx->clipped;
#else
	r->corner.x = SIS_ORG_X;
	r->corner.y = SIS_ORG_Y;
	r->extent.width = SIS_SCREEN_WIDTH;
	r->extent.height = SIS_SCREEN_HEIGHT;
	return TRUE;
#endif
}

POINT
SetContextOrigin (POINT p)
{
#ifdef RECORD_DRAW
	POINT old = hot;
	hot = p;
	return old;
#else
	return p;
#endif
}

void SetTransitionSource (const RECT *r) { (void) r; }
void ScreenTransition (int t, const RECT *r) { (void) t; (void) r; }
void BatchGraphics (void) {}

void
UnbatchGraphics (void)
{
#ifdef RECORD_DRAW
	if (in_group)
	{
		draw_emit ("[\"}\"]");
		in_group = 0;
	}
#endif
}

#ifdef RECORD_DRAW
static void
color3 (char *b, size_t n, Color c)
{
	snprintf (b, n, "%d, %d, %d", c.r, c.g, c.b);
}

static void
rect_call (const char *kind, RECT *r, Color col)
{
	char b[200], c[40];
	color3 (c, sizeof c, col);
	snprintf (b, sizeof b, "[\"%s\", %d, %d, %d, %d, %s, %s]", kind, ox () + r->corner.x, oy () + r->corner.y,
			r->extent.width, r->extent.height, c, clip4 ());
	draw_emit (b);
}
#endif

/* DrawStarMap's start (it clears the drawable once a call): a draw. */
void
ClearDrawable (void)
{
	int i;
#ifdef RECORD_DRAW
	{
		RECT r;
		char b[200], c[40];
		clip_of (&r);
		color3 (c, sizeof c, cur_ctx->bg);
		draw_emit ("[\"{\"]");
		in_group = 1;
		snprintf (b, sizeof b, "[\"c\", %d, %d, %d, %d, %s, %s]", r.corner.x, r.corner.y, r.extent.width,
				r.extent.height, c, clip4 ());
		draw_emit (b);
	}
#endif
	if (!walking)
		return;
	flush_draw ();
	draw_open = 1;
	draw_checks = checks;
	draw_clip = clip_depth & 1;
	draw_white = -1;
	for (i = 0; i < n_fleets; ++i)
	{
		draw_known[i][0] = fleets[i].known_strength;
		draw_known[i][1] = fleets[i].known_loc.x;
		draw_known[i][2] = fleets[i].known_loc.y;
	}
}

void
DrawFilledOval (RECT *r)
{
#ifdef RECORD_DRAW
	rect_call ("foval", r, cur_ctx->fg);
#else
	(void) r;
#endif
}

void
DrawOval (RECT *r, BYTE n)
{
	oval_white = cur_white;
#ifdef RECORD_DRAW
	{
		char b[200], c[40];
		color3 (c, sizeof c, cur_ctx->fg);
		snprintf (b, sizeof b, "[\"oval\", %d, %d, %d, %d, %d, %s, %s]", ox () + r->corner.x, oy () + r->corner.y,
				r->extent.width, r->extent.height, n, c, clip4 ());
		draw_emit (b);
	}
#else
	(void) r;
	(void) n;
#endif
}

void
DrawFilledRectangle (RECT *r)
{
#ifdef RECORD_DRAW
	rect_call ("r", r, cur_ctx->fg);
#else
	(void) r;
#endif
}

void
DrawStamp (STAMP *s)
{
#ifdef RECORD_DRAW
	char b[200];
	snprintf (b, sizeof b, "[\"s\", \"graphics.miscdata\", %d, %d, %d, %s]", frame_of (s->frame),
			ox () + s->origin.x, oy () + s->origin.y, clip4 ());
	draw_emit (b);
#else
	(void) s;
#endif
}

void
DrawFilledStamp (STAMP *s)
{
#ifdef RECORD_DRAW
	char b[200], c[40];
	color3 (c, sizeof c, cur_ctx->fg);
	snprintf (b, sizeof b, "[\"f\", \"graphics.miscdata\", %d, %d, %d, %s, %s]", frame_of (s->frame),
			ox () + s->origin.x, oy () + s->origin.y, c, clip4 ());
	draw_emit (b);
#else
	(void) s;
#endif
}

void
DrawPoint (POINT *p)
{
#ifdef RECORD_DRAW
	char b[200], c[40];
	color3 (c, sizeof c, cur_ctx->fg);
	snprintf (b, sizeof b, "[\"p\", %d, %d, %s, %s]", ox () + p->x, oy () + p->y, c, clip4 ());
	draw_emit (b);
#else
	(void) p;
#endif
}

void
LoadIntoExtraScreen (RECT *r)
{
#ifdef RECORD_DRAW
	char b[160];
	snprintf (b, sizeof b, "[\"k\", %d, %d, %d, %d]", r->corner.x, r->corner.y, r->extent.width, r->extent.height);
	draw_emit (b);
#else
	(void) r;
#endif
	if (walking)
	{
		flush_draw ();
		walking = 0;
	}
}

/* scan.c's: the rectangle moved to the screen, its top rounded down to even, from the extra screen. */
void
RepairBackRect (RECT *pRect)
{
#ifdef RECORD_DRAW
	RECT new_r, old_r;
	char b[160];
	GetContextClipRect (&old_r);
	new_r.corner.x = pRect->corner.x + old_r.corner.x;
	new_r.corner.y = pRect->corner.y + old_r.corner.y;
	new_r.extent = pRect->extent;
	new_r.extent.height += new_r.corner.y & 1;
	new_r.corner.y &= ~1;
	snprintf (b, sizeof b, "[\"x\", %d, %d, %d, %d]", new_r.corner.x, new_r.corner.y, new_r.extent.width,
			new_r.extent.height);
	draw_emit (b);
#else
	(void) pRect;
#endif
}

BOOLEAN
GetFrameRect (FRAME f, RECT *r)
{
#ifdef RECORD_DRAW
	if (frame_of (f) == 48)
	{
		r->corner.x = -cursor_hx;
		r->corner.y = -cursor_hy;
		r->extent.width = cursor_w;
		r->extent.height = cursor_h;
		return TRUE;
	}
	fprintf (stderr, "no rectangle for frame %d\n", frame_of (f));
	exit (3);
#else
	(void) f;
	r->corner.x = r->corner.y = 0;
	r->extent.width = r->extent.height = 1;
	return TRUE;
#endif
}

#ifdef RECORD_DRAW
/* pixmap.c's index arithmetic, on graphics.miscdata's misc_count frames. */
FRAME SetAbsFrameIndex (FRAME f, COUNT i) { (void) f; return frame_at (i % misc_count); }
FRAME
SetRelFrameIndex (FRAME f, SIZE offs)
{
	if (offs < 0)
		while ((offs += misc_count) < 0)
			;
	return frame_at ((frame_of (f) + offs) % misc_count);
}
FRAME IncFrameIndex (FRAME f) { return frame_at (frame_of (f) < misc_count - 1 ? frame_of (f) + 1 : 0); }
#else
FRAME SetAbsFrameIndex (FRAME f, COUNT i) { (void) i; return f; }
FRAME SetRelFrameIndex (FRAME f, SIZE i) { (void) i; return f; }
FRAME IncFrameIndex (FRAME f) { return f; }
#endif
FONT SetContextFont (FONT f) { return f; }
/* A sphere's label, drawn after its oval: the fleet drawn white, if that oval was. */
void
font_DrawText (TEXT *t)
{
	int i;
#ifdef RECORD_DRAW
	{
		static char b[4096];
		char c[40];
		int n, k;
		color3 (c, sizeof c, cur_ctx->fg);
		n = snprintf (b, sizeof b, "[\"t\", \"tiny\", %d, %d, %d, %d, \"", ox () + t->baseline.x, oy () + t->baseline.y,
				(int) t->align, t->CharCount == (COUNT)~0 ? -1 : (int) t->CharCount);
		for (k = 0; t->pStr && t->pStr[k] && n < (int) sizeof b - 64; ++k)
		{
			unsigned char ch = (unsigned char) t->pStr[k];
			if (ch == '"' || ch == '\\')
				n += snprintf (b + n, sizeof b - n, "\\%c", ch);
			else if (ch < 0x20)
				n += snprintf (b + n, sizeof b - n, "\\u%04x", ch);
			else
				b[n++] = ch;
		}
		snprintf (b + n, sizeof b - n, "\", %s, -1, %s]", c, clip4 ());
		draw_emit (b);
	}
#endif
	if (!draw_open || !oval_white)
		return;
	for (i = 0; i < n_fleets; ++i)
		if (t->pStr == race_label[i])
			draw_white = i;
}
void *HMalloc (size_t size) { return calloc (1, size ? size : 1); }
void HFree (void *p) { free (p); }
void log_add (log_Level level, const char *fmt, ...) { (void) level; (void) fmt; }

/* ------------------------------------------------------------ the steps */

enum { STEP_OPEN, STEP_TURN, STEP_ABORT };
struct step
{
	int kind;
	TimeCount t;
	char events[2048];   /* room for a frame of 255 characters typed (c:XX each) */
};
static struct step steps[MAX_STEPS];
static int n_steps, next_step, pending = -1;
static TEXTENTRY_STATE *entry;   /* the search's text entry while it's on */

static void
apply_events (struct step *s)
{
	char buf[sizeof s->events];
	char *tok;
	snprintf (buf, sizeof buf, "%s", s->events);
	for (tok = strtok (buf, " "); tok; tok = strtok (NULL, " "))
	{
		unsigned v;
		if (tok[0] == '+')
			key_down (atoi (tok + 1));
		else if (tok[0] == '-')
			key_up (atoi (tok + 1));
		else if (tok[0] == '=')
		{
			key_down (atoi (tok + 1));
			key_up (atoi (tok + 1));
		}
		else if (sscanf (tok, "c:%x", &v) == 1)
			type_char ((UniChar) v);
		else
		{
			fprintf (stderr, "bad event %s\n", tok);
			exit (2);
		}
	}
}

static void
hex (const char *s)
{
	if (!s)
	{
		printf ("null");
		return;
	}
	putchar ('"');
	for (; *s; ++s)
		printf ("%02x", (unsigned char) *s);
	putchar ('"');
}

static void
emit (int skipped)
{
	printf ("{\"skipped\": %s, \"open\": %s, \"search\": %s, \"cursor\": [%d, %d], \"origin\": [%d, %d], "
			"\"zoom\": %d, \"autopilot\": ",
			skipped ? "true" : "false", in_map ? "true" : "false", entry ? "true" : "false",
			cursorLoc.x, cursorLoc.y, mapOrigin.x, mapOrigin.y, zoomLevel);
	if (GLOBAL (autopilot.x) == ~0 && GLOBAL (autopilot.y) == ~0)
		printf ("null");
	else
		printf ("[%d, %d]", GLOBAL (autopilot.x), GLOBAL (autopilot.y));
	printf (", \"title\": ");
	hex (title_set ? title : 0);
	printf (", \"msg\": ");
	if (msg_set)
	{
		putchar ('[');
		hex (msg);
		printf (", %d, %d, %d]", msg_cur, msg_ex, msg_flags);
	}
	else
		printf ("null");
	printf (", \"msgflash\": %s", msg_flash ? "true" : "false");
	printf (", \"status\": ");
	hex (status_set ? status : 0);
	printf (", \"entry\": ");
	if (entry)
	{
		putchar ('[');
		hex (entry->BaseStr);
		printf (", %d, %s]", entry->CursorPos, entry->JoystickMode ? "true" : "false");
	}
	else
		printf ("null");
	printf (", \"sounds\": [%s], \"clock\": %lu", sounds, (unsigned long) now);
#ifdef RECORD_DRAW
	printf (", \"draw\": [%s]", drawn ? drawn : "");
	drawn_len = 0;
	if (drawn)
		drawn[0] = '\0';
#endif
	printf ("}\n");
	sounds[0] = '\0';
	fflush (stdout);
}

/* The next step for a turn of DoInput's loop, after recording the last
 * one's outcome; those that come while the map sleeps are recorded with
 * no turn. 0 when none is left. */
static int
next_turn (void)
{
	if (pending >= 0)
	{
		emit (0);
		pending = -1;
	}
	while (next_step < n_steps)
	{
		struct step *s = &steps[next_step++];
		if (s->kind == STEP_OPEN)
		{
			fprintf (stderr, "the map opened again while open (step %d)\n", next_step - 1);
			exit (2);
		}
		if (s->kind == STEP_ABORT)
		{
			if (s->t > now)
				now = s->t;
			apply_events (s);
			GLOBAL (CurrentActivity) |= CHECK_ABORT;
			pending = next_step - 1;
			return 1;
		}
		if (s->t < now)
		{   /* asleep */
			apply_events (s);
			emit (1);
			continue;
		}
		now = s->t;
		apply_events (s);
		pending = next_step - 1;
		return 1;
	}
	return 0;
}

typedef struct { BOOLEAN (*InputFunc) (void *pInputState); } INPUT_STATE;

/* gameinp.c's MenuKeysToSoundFlags. */
static MENU_SOUND_FLAGS
sound_flags (void)
{
	MENU_SOUND_FLAGS f = MENU_SOUND_NONE;
	if (PulsedInputState.menu[KEY_MENU_UP]) f |= MENU_SOUND_UP;
	if (PulsedInputState.menu[KEY_MENU_DOWN]) f |= MENU_SOUND_DOWN;
	if (PulsedInputState.menu[KEY_MENU_LEFT]) f |= MENU_SOUND_LEFT;
	if (PulsedInputState.menu[KEY_MENU_RIGHT]) f |= MENU_SOUND_RIGHT;
	if (PulsedInputState.menu[KEY_MENU_SELECT]) f |= MENU_SOUND_SELECT;
	if (PulsedInputState.menu[KEY_MENU_CANCEL]) f |= MENU_SOUND_CANCEL;
	if (PulsedInputState.menu[KEY_MENU_SPECIAL]) f |= MENU_SOUND_SPECIAL;
	if (PulsedInputState.menu[KEY_MENU_PAGE_UP]) f |= MENU_SOUND_PAGEUP;
	if (PulsedInputState.menu[KEY_MENU_PAGE_DOWN]) f |= MENU_SOUND_PAGEDOWN;
	if (PulsedInputState.menu[KEY_MENU_DELETE]) f |= MENU_SOUND_DELETE;
	if (PulsedInputState.menu[KEY_MENU_BACKSPACE]) f |= MENU_SOUND_DELETE;
	return f;
}

/* gameinp.c's DoInput, a turn a step. */
void
__wrap_DoInput (void *pInputState, BOOLEAN resetInput)
{
	TEXTENTRY_STATE *outer = entry;
	if (((INPUT_STATE *) pInputState)->InputFunc == (void *) DoTextEntry)
		entry = (TEXTENTRY_STATE *) pInputState;
	if (resetInput)
		FlushInput ();
	do
	{
		MENU_SOUND_FLAGS f, s0, s1;
		if (!next_turn ())
		{
			fprintf (stderr, "the steps ran out with the map open\n");
			exit (3);
		}
		UpdateInputState ();
		f = sound_flags ();
		GetMenuSounds (&s0, &s1);
		if (f & (s0 | s1))
			sound ((f & s1) ? "success" : "move");
	} while (((INPUT_STATE *) pInputState)->InputFunc (pInputState));
	if (resetInput)
		FlushInput ();
	entry = outer;
}

/* ------------------------------------------------------------ main */

static char line[65536];

static char *
read_line (void)
{
	if (!fgets (line, sizeof line, stdin))
	{
		fprintf (stderr, "input ended early\n");
		exit (2);
	}
	line[strcspn (line, "\n")] = '\0';
	return line;
}

static char *
unhex (const char *h)
{
	size_t n = strlen (h), i;
	char *s = calloc (1, n / 2 + 1);
	if (!strcmp (h, "-"))
		return s;
	for (i = 0; i + 1 < n; i += 2)
	{
		unsigned v;
		sscanf (h + i, "%2x", &v);
		s[i / 2] = (char) v;
	}
	return s;
}

int
main (void)
{
	int i, activity, x, y, ax, ay, side, portal;
	char *tok;

	game_n = atoi (read_line ());
	game = calloc (game_n, sizeof *game);
	for (i = 0; i < game_n; ++i)
		game[i] = unhex (read_line ());
	for (i = 0; i < 3; ++i)
	{
		char *s = unhex (read_line ());
		snprintf (joy[i], sizeof joy[i], "%s", s);
		free (s);
	}
	for (tok = strtok (read_line (), " "); tok; tok = strtok (NULL, " "))
	{
		int ch, dw, dh, hy;
		if (sscanf (tok, "%d:%d:%d:%d", &ch, &dw, &dh, &hy) == 4 && ch >= 0 && ch < 0x10000)
		{
			tiny_glyphs[ch].dw = dw;
			tiny_glyphs[ch].dh = dh;
			tiny_glyphs[ch].hy = hy;
			tiny_glyphs[ch].known = 1;
		}
	}
	if (sscanf (read_line (), "%d %d %d %d %d %d %d", &activity, &x, &y, &ax, &ay, &side, &portal) != 7)
	{
		fprintf (stderr, "bad place\n");
		exit (2);
	}
	for (;;)
	{
		char *l = read_line ();
		char kind[16];
		unsigned long t;
		int n = 0;
		if (!strcmp (l, "end"))
			break;
		if (!strncmp (l, "fleets ", 7))
		{
			n_fleets = atoi (l + 7);
			if (n_fleets < 0 || n_fleets > MAX_FLEETS)
			{
				fprintf (stderr, "bad fleets %s\n", l);
				exit (2);
			}
			for (i = 0; i < n_fleets; ++i)
			{
				int ks, kx, ky, as, ax, ay;
				if (sscanf (read_line (), "%d %d %d %d %d %d", &ks, &kx, &ky, &as, &ax, &ay) != 6)
				{
					fprintf (stderr, "bad fleet\n");
					exit (2);
				}
				fleets[i].known_strength = (COUNT) ks;
				fleets[i].known_loc.x = (COORD) kx;
				fleets[i].known_loc.y = (COORD) ky;
				fleets[i].actual_strength = (COUNT) as;
				fleets[i].loc.x = (COORD) ax;
				fleets[i].loc.y = (COORD) ay;
				fleets[i].race_strings = (STRING) (intptr_t) (RACE_BASE + 16 * i);
				snprintf (race_label[i], sizeof race_label[i], "R%d", i);
				fleets[i].pred = i ? &fleets[i - 1] : 0;
				fleets[i].succ = i + 1 < n_fleets ? &fleets[i + 1] : 0;
			}
			continue;
		}
		if (!strncmp (l, "fuel ", 5))
		{
			fuel_on_board = strtoul (l + 5, 0, 10);
			continue;
		}
		if (!strncmp (l, "miscdata ", 9))
		{
			if (sscanf (l + 9, "%d %d %d %d %d", &misc_count, &cursor_hx, &cursor_hy, &cursor_w, &cursor_h) != 5
					|| misc_count <= 0)
			{
				fprintf (stderr, "bad miscdata %s\n", l);
				exit (2);
			}
			continue;
		}
		if (!strncmp (l, "anykey", 6))
		{
			char *tk;
			for (tk = strtok (l + 6, " ,"); tk; tk = strtok (NULL, " ,"))
			{
				if (n_key_ranges == 64 || sscanf (tk, "%d-%d", &key_from[n_key_ranges], &key_to[n_key_ranges]) != 2)
				{
					fprintf (stderr, "bad key range %s\n", tk);
					exit (2);
				}
				++n_key_ranges;
			}
			continue;
		}
		if (n_steps == MAX_STEPS || sscanf (l, "%15s %lu %n", kind, &t, &n) < 2
				|| strlen (l + n) >= sizeof steps[n_steps].events)
		{
			fprintf (stderr, "bad step %s\n", l);
			exit (2);
		}
		steps[n_steps].kind = !strcmp (kind, "open") ? STEP_OPEN : !strcmp (kind, "abort") ? STEP_ABORT : STEP_TURN;
		steps[n_steps].t = (TimeCount) t;
		snprintf (steps[n_steps].events, sizeof steps[n_steps].events, "%s", l + n);
		++n_steps;
	}

	GameStrings = (STRING) GAME_TABLE;
	star_array = starmap_array;
	memset (&GlobData, 0, sizeof GlobData);
	if (n_fleets > 0)
	{
		GLOBAL (avail_race_q).head = &fleets[0];
		GLOBAL (avail_race_q).tail = &fleets[n_fleets - 1];
	}
	SetLinkSize (&GLOBAL (avail_race_q), sizeof (FLEET_INFO));
#ifdef QUEUE_TABLE
	GLOBAL (avail_race_q).pq_tab = (BYTE *) fleets;
	GLOBAL (avail_race_q).num_objects = MAX_FLEETS;
#endif
	GLOBAL_SIS (FuelOnBoard) = (DWORD) fuel_on_board;
#ifdef RECORD_DRAW
	MiscDataFrame = frame_at (0);
	SpaceContext = (CONTEXT) (intptr_t) 1;
	StatusContext = (CONTEXT) (intptr_t) 2;
	OffScreenContext = (CONTEXT) (intptr_t) 3;
	ScreenContext = (CONTEXT) (intptr_t) 4;
	contexts[0].clipped = 1;   /* SpaceContext: the SIS window (border.c's InitSISContexts) */
	contexts[0].clip.corner.x = SIS_ORG_X;
	contexts[0].clip.corner.y = SIS_ORG_Y;
	contexts[0].clip.extent.width = SIS_SCREEN_WIDTH;
	contexts[0].clip.extent.height = SIS_SCREEN_HEIGHT;
	cur_ctx = &contexts[3];
#endif
	SET_GAME_STATE (ARILOU_SPACE_SIDE, side);
	SET_GAME_STATE (ARILOU_SPACE, portal);
	if (activity == 0)
	{
		GLOBAL (CurrentActivity) = IN_HYPERSPACE;
		GLOBAL_SIS (log_x) = UNIVERSE_TO_LOGX (x);
		GLOBAL_SIS (log_y) = UNIVERSE_TO_LOGY (y);
	}
	else
	{
		GLOBAL (CurrentActivity) = IN_INTERPLANETARY;
		for (CurStarDescPtr = star_array; CurStarDescPtr->star_pt.x != x || CurStarDescPtr->star_pt.y != y;
				++CurStarDescPtr)
			if (CurStarDescPtr->star_pt.x > MAX_X_UNIVERSE)
			{
				fprintf (stderr, "no star at %d, %d\n", x, y);
				exit (2);
			}
	}
	GLOBAL (autopilot.x) = ax;
	GLOBAL (autopilot.y) = ay;
	if (activity == 0)
		printf ("{\"ship\": [%d, %d]}\n", LOGX_TO_UNIVERSE (GLOBAL_SIS (log_x)), LOGY_TO_UNIVERSE (GLOBAL_SIS (log_y)));
	else
		printf ("{\"ship\": [%d, %d]}\n", CurStarDescPtr->star_pt.x, CurStarDescPtr->star_pt.y);

	while (next_step < n_steps)
	{
		struct step *s = &steps[next_step++];
		if (s->kind != STEP_OPEN)
		{
			fprintf (stderr, "step %d: the map isn't open\n", next_step - 1);
			exit (2);
		}
		if (s->t > now)
			now = s->t;
		apply_events (s);
		GLOBAL (CurrentActivity) &= ~CHECK_ABORT;
		title_set = msg_set = status_set = msg_flash = 0;
		pending = next_step - 1;
		in_map = 1;
		walking = n_fleets >= 0;
		clip_depth = 0;
		StarMap ();
		in_map = 0;
		emit (0);
		pending = -1;
	}
	if (n_fleets >= 0)
		printf ("{\"walk\": [%s], \"checks\": %d}\n", walk_buf, checks);
	return 0;
}
