/*
 * Attack on Crateris: record UQM's Super Melee setup screen driven by keys
 * (its menu, the fleets' grid, the ship pick, the team name typed, Load's
 * list and Save), for the C# port (docs/plans/stage-6.md, 6d item 3).
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 *
 * golden/melee.c is included whole but for its input and main (built with
 * MELEE_MENU): with it UQM's melee.c and loadmele.c, the ships, the
 * strings and a folder of ours as UQM's configuration folder. Then UQM's
 * supermelee/buildpick.c. Linked as melee is (golden/melee_stubs.c for
 * what draws, less what's here), and with UQM's real gameinp.c (the keys'
 * repeat, the menu sounds' pair, FlushInput), getchar.c (DoTextEntry),
 * libs/strings/unicode.c and util.c (WaitForAnyButton). UQM's own Melee ()
 * runs from its start to its end, built without its network melee, so the
 * menu has no "Net..." entries.
 *
 * This program's own: the clock and the keys (as golden/starmap.c has
 * them), the sounds (recorded), the joystick alphabet and the font's
 * widths (invented: a letter 6 pixels, 'W' 12, 'i' 5), Battle (recorded; it
 * leaves no menu sounds, as battle.c:265 sets them, and flushes the keys,
 * as the port does after a battle, whose keys go another way), "Saving . . ."
 * (recorded) and SaveProblem (its WaitForAnyButton, without its box).
 *
 * The clock only moves as the steps say, UQM's sleeps moving it not at
 * all: DoInput (the linker's --wrap of UQM's) takes a step for each turn
 * of its loop, and so does each AnyButtonPress (wrapped) of SaveProblem's
 * wait.
 *
 * Usage: meleemenu DIR STRINGS [FRAMES] < STEPS
 *   DIR and STRINGS as golden/melee.c's. STEPS, a line each: "turn T
 *   EVENTS" a turn at time T (ticks), "abort T EVENTS" one with CHECK_ABORT
 *   set; EVENTS space-separated: +MASK a key goes down, -MASK one comes up,
 *   =MASK one pressed and let go, MASK the menu keys it's bound to (bit i
 *   KEY_MENU_UP + i); c:HEX a character typed (UniChar, hex).
 *
 * Output: a JSON line as the first step is asked for, then one after each
 * step (as the next is asked for, or as the screen closes): {"state":
 * "menu", "edit", "name", "pick", "load", "problem", "confirm" or
 * "closed"; "option": MeleeOption (0 to 7 the menu's entries, CONTROLS_TOP
 * to QUIT_BOT, 8 EDIT_MELEE, 9 BUILD_PICK); "at": [side, row, col]; "ship":
 * currentShip (255 none); "panel": what the ship's panel shows: null (as
 * the screen is drawn), "slot" ("Empty Slot"), "name" ("Team Name") or a
 * ship; "load": [top, cur]; "controls": PlayerControl; "teams": each
 * [name in hex, [14 ships], value]; "entry": [text in hex, CursorPos,
 * JoystickMode] while the name is typed, else null; "sounds": the menu
 * sounds since the step was taken; "events": "saving" ("Saving . . ." put
 * up) and "battle" (the battle started, and over)}.
 *
 * Built with RECORD_DRAW too (6d item 4) it records what the screen draws,
 * with UQM's own shipstat.c (the ship's panel), gameopt.c (ConfirmSaveLoad),
 * save.c (SaveProblem), libs/graphics/pixmap.c and boxint.c: the events
 * above taken from them by the linker's --wrap. Another argument, FRAMES: a
 * file of "RESOURCE COUNT" lines, then "RESOURCE:INDEX:HOTX:HOTY:WIDTH:HEIGHT"
 * ones (graphics.meleemenu's 27 and 28), from the content. The game's strings
 * are "{gs:N}" (GAME_STRING's index) but for the first five prebuilt teams'
 * names, and the ship I's race's name on its panel is "{ship I}". An event
 * more, a change from elsewhere, made as the turn begins (where UQM's
 * netmelee hears of one): n:c:SIDE:CONTROL a side's PlayerControl (drawn as
 * check_for_disconnects draws one), n:s:SIDE:SLOT:SHIP a slot's ship and
 * n:n:SIDE:HEX a team's name (Melee_RemoteChange_*'s Melee_Change_*); SIDE 0
 * is the top's.
 *
 * Each line then has "draw": the calls made since the step was taken (the
 * first line's: BuildBuildPickFrame's, into its own picture, and without a
 * melee.cfg the default teams', before the screen is there), as
 * golden/screens.c writes them, in the screen's coordinates, CLIP the
 * context's clip rectangle: ["s", RESOURCE, frame, x, y, CLIP] DrawStamp,
 * ["f", RESOURCE, frame, x, y, r, g, b, CLIP] DrawFilledStamp, ["r" (or "o",
 * "c"), x, y, w, h, r, g, b, CLIP] DrawFilledRectangle (DrawRectangle,
 * ClearDrawable), ["t", font, x, y, align, count, text, r, g, b, CLIP]
 * font_DrawText (count -1 for all of it), ["save" (or "restore"), x, y, w, h,
 * CLIP] SaveContextFrame (its picture put back), ["pick", x, y, CLIP]
 * BuildBuildPickFrame's picture, its corner there; and ["{"] and ["}"] for
 * BatchGraphics and UnbatchGraphics, which only group them. RESOURCE is a
 * ship's as "icons:I" or "melee:I". A frame whose hot spot UQM sets
 * (SetFrameHot) is recorded where the content's puts it.
 *
 * Built with MELEE_PICK too it's the first part of golden/meleepick.c, which
 * drives the battle's picks (6d item 5): the clock, the keys and the drawing
 * here; the steps, DoInput, Battle and main are left out. What it draws into
 * the picks' boxes (BuildPickMeleeFrame's picture of two frames, "box") is
 * kept with them, and what flash.c draws into its own pictures ("flash") is
 * only their strength.
 */

#include "melee.c"
#include "supermelee/buildpick.c"

#include "controls.h"
#include "istrtab.h"   /* JOYSTICK_ALPHA_STRTAB */
#include "util.h"
#include "libs/inplib.h"
#include "libs/unicode.h"

#define START_BIT 0x10000   /* vcontrol.h's VCONTROL_STARTBIT */
#define COUNT_MASK 0x0FFFF
#define KBDBUFSIZE (1 << 8)
#define MAX_STEPS 16384

volatile int GameActive = 1, QuitPosted;
SOUND MenuSounds;
#ifndef RECORD_DRAW
CONTEXT OffScreenContext;
#endif

/* ------------------------------------------------------------ the clock */

static TimeCount now;

TimeCount GetTimeCounter (void) { return now; }
#ifndef MELEE_PICK
void SleepThread (TimePeriod d) { (void) d; }
void SleepThreadUntil (TimeCount t) { (void) t; }
#endif
void TaskSwitch (void) {}

/* ------------------------------------------------------------ the input layer, as golden/starmap.c's */

static UniChar kbdbuf[KBDBUFSIZE];
static int kbdhead, kbdtail;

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
	}
}

void
TFB_ResetControls (void)
{
	memset ((void *) &ImmediateInputState, 0, sizeof ImmediateInputState);
	kbdhead = kbdtail = 0;
}

void
BeginInputFrame (void)
{
	int i;
	for (i = 0; i < NUM_MENU_KEYS; ++i)
		ImmediateInputState.menu[i] &= COUNT_MASK;
#ifdef MELEE_PICK
	for (i = 0; i < NUM_TEMPLATES * NUM_KEYS; ++i)
		ImmediateInputState.key[i / NUM_KEYS][i % NUM_KEYS] &= COUNT_MASK;
#endif
}

void EnterCharacterMode (void) { TFB_ResetControls (); }
void ExitCharacterMode (void) { TFB_ResetControls (); }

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

UniChar GetLastCharacter (void) { return 0; }

/* ------------------------------------------------------------ what's recorded as it happens */

static char sounds[4096], events[256], panel[16] = "null";
static TEXTENTRY_STATE *entry;   /* the team name's, while it's typed */
static int in_problem;

static void
add (char *list, size_t size, const char *word)
{
	size_t n = strlen (list);
	snprintf (list + n, size - n, "%s\"%s\"", n ? ", " : "", word);
}

void
PlayMenuSound (MENU_SOUND_EFFECT S)
{
	static const char *names[] = { "move", "success", "failure", "invoked" };
	add (sounds, sizeof sounds, names[S]);
}

#ifndef MELEE_PICK

bool SetPlayerInputAll (void) { return true; }   /* or StartMelee starts no battle */

BOOLEAN
Battle (BattleFrameCallback *callback)
{
	(void) callback;
	add (events, sizeof events, "battle");
	SetMenuSounds (MENU_SOUND_NONE, MENU_SOUND_NONE);
	FlushInput ();
	return TRUE;
}

#endif  /* !MELEE_PICK */

/* The ship's panel shows a ship. */
static void
panel_ship (const SHIP_INFO *SIPtr)
{
	int i;
	for (i = 0; i < NUM_MELEE_SHIPS; ++i)
	{
		HMASTERSHIP h = GetStarShipFromIndex (&master_q, i);
		if (&LockMasterShip (&master_q, h)->ShipInfo == SIPtr)
			sprintf (panel, "%d", i);
	}
}

/* DrawMeleeShipStrings' first words, "Empty" or "Team" (main's strings). */
static void
panel_words (const TEXT *t)
{
	if (!strcmp (t->pStr, GAME_STRING (MELEE_STRING_BASE + 0)))
		strcpy (panel, "\"slot\"");
	else if (!strcmp (t->pStr, GAME_STRING (MELEE_STRING_BASE + 2)))
		strcpy (panel, "\"name\"");
}

DWORD TFB_SeedRandom (DWORD seed) { return seed; }
void DoShipSpin (COUNT index, MUSIC_REF hMusic) { (void) index; (void) hMusic; }

#ifndef RECORD_DRAW

void
ConfirmSaveLoad (STAMP *MsgStamp)
{
	MsgStamp->frame = 0;
	add (events, sizeof events, "saving");
}

void
SaveProblem (void)
{
	in_problem = 1;
	WaitForAnyButton (TRUE, WAIT_INFINITE, FALSE);
	in_problem = 0;
}

/* InitMelee's: the screen drawn afresh, the panel as its picture has it. */
void ClearDrawable (void) { strcpy (panel, "null"); }

void
InitShipStatus (SHIP_INFO *SIPtr, STARSHIP *StarShipPtr, RECT *pClipRect)
{
	(void) StarShipPtr;
	(void) pClipRect;
	panel_ship (SIPtr);
}

void ClearShipStatus (COORD y) { (void) y; }
void font_DrawText (TEXT *t) { panel_words (t); }

/* ------------------------------------------------------------ buildpick.c's drawing: nothing */

DRAWABLE CreateDrawable (CREATE_FLAGS f, SIZE w, SIZE h, COUNT n) { (void) f; (void) w; (void) h; (void) n; return 0; }
HOT_SPOT MAKE_HOT_SPOT (COORD x, COORD y) { HOT_SPOT h = { x, y }; return h; }
HOT_SPOT SetFrameHot (FRAME f, HOT_SPOT h) { (void) f; return h; }
void DrawFilledStamp (STAMP *s) { (void) s; }
void BoxUnion (RECT *a, RECT *b, RECT *u) { (void) b; *u = *a; }

#else  /* RECORD_DRAW */

#include "libs/graphics/drawable.h"

int optWhichMenu = OPT_PC;
FRAME StatusFrame;

struct calls { char *s; size_t len, cap; };
static struct calls drawn;

#ifdef MELEE_PICK
static struct calls *drawn_to (void);   /* the screen's, or a box's */
#else
static struct calls *drawn_to (void) { return &drawn; }
#endif

static void
draw_emit (const char *format, ...)
{
	struct calls *to = drawn_to ();
	va_list args;
	size_t n;
	va_start (args, format);
	n = vsnprintf (NULL, 0, format, args);
	va_end (args);
	if (to->len + n + 3 > to->cap)
	{
		to->cap = (to->len + n + 3) * 2;
		to->s = realloc (to->s, to->cap);
	}
	if (to->len)
	{
		to->s[to->len++] = ',';
		to->s[to->len++] = ' ';
	}
	va_start (args, format);
	vsnprintf (to->s + to->len, n + 1, format, args);
	va_end (args);
	to->len += n;
}

struct font_desc { const char *name; };
static struct font_desc starcon = { "starcon" }, tiny = { "tiny" }, micro = { "micro" };
FONT StarConFont = &starcon, TinyFont = &tiny, MicroFont = &micro;

struct context_desc { int clipped; RECT clip; POINT origin; Color fg, bg; FONT font; FRAME to; DrawMode mode; };
static struct context_desc screen_ctx, space_ctx, offscreen_ctx, status_ctx;
CONTEXT ScreenContext = &screen_ctx, SpaceContext = &space_ctx, OffScreenContext = &offscreen_ctx,
		StatusContext = &status_ctx;
static CONTEXT cur = &screen_ctx;

CONTEXT SetContext (CONTEXT c) { CONTEXT old = cur; if (c) cur = c; return old; }
Color SetContextForeGroundColor (Color c) { Color old = cur->fg; cur->fg = c; return old; }
Color SetContextBackGroundColor (Color c) { Color old = cur->bg; cur->bg = c; return old; }
FONT SetContextFont (FONT f) { FONT old = cur->font; cur->font = f; return old; }
FRAME SetContextFGFrame (FRAME f) { FRAME old = cur->to; cur->to = f; return old; }
POINT SetContextOrigin (POINT p) { POINT old = cur->origin; cur->origin = p; return old; }
void FlushGraphics (void) {}
void BatchGraphics (void) { draw_emit ("[\"{\"]"); }
void UnbatchGraphics (void) { draw_emit ("[\"}\"]"); }

BOOLEAN
SetContextClipRect (RECT *r)
{
	cur->clipped = r != 0;
	if (r)
		cur->clip = *r;
	return TRUE;
}

BOOLEAN
GetContextClipRect (RECT *r)
{
	if (cur->clipped)
		*r = cur->clip;
	else
	{
		r->corner.x = r->corner.y = 0;
		r->extent.width = ScreenWidth;
		r->extent.height = ScreenHeight;
	}
	return cur->clipped;
}

/* The drawing's origin on the screen: the clip rectangle's corner and the context's origin. */
static int ox (void) { return (cur->clipped ? cur->clip.corner.x : 0) + cur->origin.x; }
static int oy (void) { return (cur->clipped ? cur->clip.corner.y : 0) + cur->origin.y; }

static const char *
clip4 (void)
{
	static char b[64];
	RECT r;
	GetContextClipRect (&r);
	snprintf (b, sizeof b, "%d, %d, %d, %d", r.corner.x, r.corner.y, r.extent.width, r.extent.height);
	return b;
}

static void
rect_call (const char *kind, int x, int y, EXTENT e, Color c)
{
	draw_emit ("[\"%s\", %d, %d, %d, %d, %d, %d, %d, %s]", kind, x, y, e.width, e.height, c.r, c.g, c.b, clip4 ());
}

void DrawFilledRectangle (RECT *r) { rect_call ("r", ox () + r->corner.x, oy () + r->corner.y, r->extent, cur->fg); }
void DrawRectangle (RECT *r) { rect_call ("o", ox () + r->corner.x, oy () + r->corner.y, r->extent, cur->fg); }

#ifdef MELEE_PICK
static struct picture *to_flash (void);   /* flash.c's picture drawn into, or none */
#endif

/* InitMelee's: the screen drawn afresh, the panel as its picture has it. */
void
ClearDrawable (void)
{
	RECT r;
#ifdef MELEE_PICK
	if (to_flash ())
		return;
#endif
	GetContextClipRect (&r);
	rect_call ("c", r.corner.x, r.corner.y, r.extent, cur->bg);
	strcpy (panel, "null");
}

void
font_DrawText (TEXT *t)
{
	char text[512];
	int n = 0, count = t->CharCount;
	const char *s;
	panel_words (t);
	for (s = t->pStr; *s && n < (int) sizeof text - 8; ++s)
	{
		if (*s == '"' || *s == '\\')
			text[n++] = '\\';
		text[n++] = *s;
	}
	text[n] = '\0';
	if (count >= (int) utf8StringCount (t->pStr))
		count = -1;
	draw_emit ("[\"t\", \"%s\", %d, %d, %d, %d, \"%s\", %d, %d, %d, %s]", cur->font->name, ox () + t->baseline.x,
			oy () + t->baseline.y, (int) t->align, count, text, cur->fg.r, cur->fg.g, cur->fg.b, clip4 ());
}

/* ------------------------------------------------------------ the pictures: a drawable of so many frames for each */

struct picture { char name[64]; int count, w, h, factor; struct owned_drawable *d; };
struct owned_drawable { DRAWABLE_DESC d; struct picture *of; };
#ifdef MELEE_PICK
#define MAX_PICTURES 65536   /* a flash's too, up to ten for each place it's been */
#else
#define MAX_PICTURES 1024
#endif
static struct picture pictures[MAX_PICTURES];   /* the content's, then the pick's and the ones SaveContextFrame keeps */
static int num_pictures;
static struct { const char *name; int index; HOT_SPOT hot, own; EXTENT size; int set; } rects[8];
static int num_rects;

static DRAWABLE
new_picture (const char *name, int count, int w, int h)
{
	struct picture *p = &pictures[num_pictures++];
	int i;
	if (num_pictures > MAX_PICTURES - 1)
	{
		fprintf (stderr, "too many pictures\n");
		exit (3);
	}
	snprintf (p->name, sizeof p->name, "%s", name);
	p->count = count;
	p->w = w;
	p->h = h;
	p->d = calloc (1, sizeof *p->d);
	p->d->of = p;
	p->d->d.MaxIndex = count - 1;
	p->d->d.Frame = calloc (count, sizeof (FRAME_DESC));
	for (i = 0; i < count; ++i)
	{
		p->d->d.Frame[i].Index = i;
		p->d->d.Frame[i].parent = &p->d->d;
	}
	return &p->d->d;
}

static struct picture *
picture_of (FRAME f)
{
	return ((struct owned_drawable *) f->parent)->of;
}

void *
LoadGraphicInstance (RESOURCE res)
{
	int i;
	for (i = 0; i < num_pictures; ++i)
		if (!strcmp (pictures[i].name, res))
			return &pictures[i].d->d;
	if (!strcmp (res, MELEE_SCREEN_PMAP_ANIM) || !strcmp (res, STATUS_MASK_PMAP_ANIM))
	{
		fprintf (stderr, "no picture %s\n", res);
		exit (3);
	}
	return 0;   /* another screen's (BuildPickMeleeFrame's) */
}

#ifdef MELEE_PICK
static const char *made_name (int frames);   /* the picks' boxes, or a flash's picture */
#else
static const char *made_name (int frames) { (void) frames; return "pick"; }
#endif
DRAWABLE CreateDrawable (CREATE_FLAGS f, SIZE w, SIZE h, COUNT n) { (void) f; return new_picture (made_name (n), n, w, h); }

DRAWABLE
CopyContextRect (const RECT *r)
{
	draw_emit ("[\"save\", %d, %d, %d, %d, %s]", ox () + r->corner.x, oy () + r->corner.y, r->extent.width, r->extent.height, clip4 ());
	return new_picture ("saved", 1, r->extent.width, r->extent.height);
}

HOT_SPOT MAKE_HOT_SPOT (COORD x, COORD y) { HOT_SPOT h = { x, y }; return h; }

/* A frame whose rectangle is asked for or whose hot spot is set: the pick's, or one of FRAMES'. */
static int
rect_of (FRAME f)
{
	int i;
	const struct picture *p = picture_of (f);
	for (i = 0; i < num_rects; ++i)
		if (!strcmp (rects[i].name, p->name) && rects[i].index == GetFrameIndex (f))
			return i;
	if (strcmp (p->name, "pick") && strcmp (p->name, "box"))
		return -1;
	rects[num_rects].name = p->name;
	rects[num_rects].index = GetFrameIndex (f);
	rects[num_rects].size.width = p->w;
	rects[num_rects].size.height = p->h;
	return num_rects++;
}

HOT_SPOT
SetFrameHot (FRAME f, HOT_SPOT h)
{
	int i = rect_of (f);
	HOT_SPOT old = rects[i].hot;
	rects[i].hot = h;
	return old;
}

BOOLEAN
GetFrameRect (FRAME f, RECT *r)
{
	int i = rect_of (f);
	if (i < 0)
	{
		fprintf (stderr, "no rectangle for %s %d\n", picture_of (f)->name, GetFrameIndex (f));
		exit (3);
	}
	r->corner.x = -rects[i].hot.x;
	r->corner.y = -rects[i].hot.y;
	r->extent = rects[i].size;
	return TRUE;
}

/* A stamp's place, its own hot spot the content's: moved for one that's set. */
static POINT
stamp_at (const STAMP *s)
{
	POINT p = { ox () + s->origin.x, oy () + s->origin.y };
	int i = rect_of (s->frame);
	if (i >= 0)
	{
		p.x += rects[i].own.x - rects[i].hot.x;
		p.y += rects[i].own.y - rects[i].hot.y;
	}
	return p;
}

#ifdef MELEE_PICK
static int stamp_of_the_picks (const STAMP *s, const struct picture *p, POINT at);   /* a box, or a flash's */
#endif

void
DrawStamp (STAMP *s)
{
	POINT at;
	const struct picture *p;
	if (!s->frame)
		return;
	at = stamp_at (s);
	p = picture_of (s->frame);
#ifdef MELEE_PICK
	if (stamp_of_the_picks (s, p, at))
		return;
#endif
	if (!strcmp (p->name, "saved"))
		draw_emit ("[\"restore\", %d, %d, %d, %d, %s]", at.x, at.y, p->w, p->h, clip4 ());
	else if (!strcmp (p->name, "pick"))
		draw_emit ("[\"pick\", %d, %d, %s]", at.x, at.y, clip4 ());
	else
		draw_emit ("[\"s\", \"%s\", %d, %d, %d, %s]", p->name, GetFrameIndex (s->frame), at.x, at.y, clip4 ());
}

void
DrawFilledStamp (STAMP *s)
{
	POINT at = stamp_at (s);
	draw_emit ("[\"f\", \"%s\", %d, %d, %d, %d, %d, %d, %s]", picture_of (s->frame)->name, GetFrameIndex (s->frame), at.x, at.y,
			cur->fg.r, cur->fg.g, cur->fg.b, clip4 ());
}

/* FRAMES, and what of it the ships' descriptions have. */
static void
read_pictures (const char *path)
{
	char line[256], name[64];
	int n, x, y, w, h, i;
	RECT status = { { SPACE_WIDTH + SAFE_X, SAFE_Y }, { STATUS_WIDTH, STATUS_HEIGHT } };   /* setup.c's InitContexts */
	FILE *f = fopen (path, "r");
	while (f && fgets (line, sizeof line, f))
	{
		char *colon = strchr (line, ':');
		if (sscanf (line, "%63s %d", name, &n) == 2)
			new_picture (name, n, 0, 0);
		else if (colon && sscanf (colon, ":%d:%d:%d:%d:%d", &n, &x, &y, &w, &h) == 5)
		{
			*colon = '\0';
			rects[num_rects].name = strdup (line);
			rects[num_rects].index = n;
			rects[num_rects].hot = rects[num_rects].own = MAKE_HOT_SPOT (x, y);
			rects[num_rects].size.width = w;
			rects[num_rects++].size.height = h;
		}
	}
	if (!f)
		exit (3);
	fclose (f);
	status_ctx.clipped = 1;
	status_ctx.clip = status;
	StatusFrame = CaptureDrawable (LoadGraphicInstance (STATUS_MASK_PMAP_ANIM));
	for (i = 0; i < NUM_MELEE_SHIPS; ++i)
	{
		SHIP_INFO *info = &LockMasterShip (&master_q, GetStarShipFromIndex (&master_q, i))->ShipInfo;
		STRING_TABLE_ENTRY_DESC *race = SetAbsStringTableIndex (info->race_strings, 1);
		snprintf (name, sizeof name, "icons:%d", i);
		info->icons = CaptureDrawable (new_picture (name, 4, 0, 0));
		snprintf (name, sizeof name, "melee:%d", i);
		info->melee_icon = CaptureDrawable (new_picture (name, 2, 0, 0));
		snprintf (name, sizeof name, "{ship %d}", i);
		race->data = strdup (name);
		race->length = strlen (name);
	}
}

/* ------------------------------------------------------------ the events, from UQM's own functions (--wrap) */

void __real_InitShipStatus (SHIP_INFO *SIPtr, STARSHIP *StarShipPtr, RECT *pClipRect);
void __real_ConfirmSaveLoad (STAMP *MsgStamp);
void __real_SaveProblem (void);

void
__wrap_InitShipStatus (SHIP_INFO *SIPtr, STARSHIP *StarShipPtr, RECT *pClipRect)
{
	panel_ship (SIPtr);
	__real_InitShipStatus (SIPtr, StarShipPtr, pClipRect);
}

void
__wrap_ConfirmSaveLoad (STAMP *MsgStamp)
{
	add (events, sizeof events, "saving");
	__real_ConfirmSaveLoad (MsgStamp);
}

void
__wrap_SaveProblem (void)
{
	in_problem = 1;
	__real_SaveProblem ();
	in_problem = 0;
}

/* A change from elsewhere: "n:c:SIDE:CONTROL", "n:s:SIDE:SLOT:SHIP" or "n:n:SIDE:HEX". */
static void
from_elsewhere (const char *event)
{
	int side = event[4] - '0', a, b;
	char name[256];
	if (event[2] == 'c')
	{
		PlayerControl[1 - side] = atoi (event + 6);
		DrawControls (1 - side, FALSE);
	}
	else if (event[2] == 's' && sscanf (event + 6, "%d:%d", &a, &b) == 2)
		Melee_Change_ship (pMeleeState, side, a, b);
	else
	{
		from_hex (name, event + 6);
		Melee_Change_teamName (pMeleeState, side, name);
	}
}

#endif  /* RECORD_DRAW */

/* ------------------------------------------------------------ the text entry's font and joystick alphabet */

/* font.c's TextRect over the invented font: every character 6 pixels
 * wide, 'W' 12 and 'i' 5, its spacing in it (the last's isn't counted), 8
 * high (its spacing in it too), 7 of them above the baseline. */
BOOLEAN
TextRect (TEXT *lpText, RECT *pRect, BYTE *pdelta)
{
	const unsigned char *s = (const unsigned char *) lpText->pStr;
	UniChar c;
	int width = 0, count = 0;
	while (count < lpText->CharCount && (c = getCharFromString (&s)) != 0)
	{
		int w = c == 'W' ? 12 : c == 'i' ? 5 : 6;
		width += w;
		++count;
		if (pdelta)
			*pdelta++ = w;
	}
	lpText->CharCount = count;
	pRect->corner = lpText->baseline;
	pRect->extent.width = pRect->extent.height = 0;
	if (width == 0)
		return FALSE;
	if (pdelta)
		--pdelta[-1];
	--width;
	pRect->corner.x -= lpText->align == ALIGN_CENTER ? width >> 1 : lpText->align == ALIGN_RIGHT ? width : 0;
	pRect->corner.y -= 7;
	pRect->extent.width = width;
	pRect->extent.height = 8;
	return TRUE;
}

STRING_TABLE
LoadStringTableInstance (RESOURCE res)
{
	STRING_TABLE table;
	if (strcmp (res, JOYSTICK_ALPHA_STRTAB))
		return 0;
	table = AllocStringTable (3, 0);
	table->strings[0].data = strdup (" ABCDEFGHIJKLMNOPQRSTUVWXYZ-");
	table->strings[1].data = strdup ("ABCDEFGHIJKLMNOPQRSTUVWXYZ");
	table->strings[2].data = strdup ("abcdefghijklmnopqrstuvwxyz");
	return table;
}

#ifndef MELEE_PICK

/* ------------------------------------------------------------ the steps */

struct step { int abort; TimeCount t; char *events; };
static struct step steps[MAX_STEPS];
static int num_steps, next_step;

static void
emit (int closed)
{
	const MELEE_STATE *pMS = pMeleeState;
	const char *state = closed ? "closed" : in_problem ? "problem" : entry ? "name"
			: pMS->InputFunc == DoMelee ? "menu" : pMS->InputFunc == DoEdit ? "edit"
			: pMS->InputFunc == DoPickShip ? "pick" : pMS->InputFunc == DoLoadTeam ? "load"
			: pMS->InputFunc == DoConfirmSettings ? "confirm" : "?";
	printf ("{\"state\": \"%s\", \"option\": %d, \"at\": [%d, %d, %d], \"ship\": %d, \"panel\": %s, \"load\": [%d, %d], "
			"\"setup\": ", state, pMS->MeleeOption, pMS->side, pMS->row, pMS->col, (int) pMS->currentShip, panel,
			pMS->load.top, pMS->load.cur);
	print_setup (pMS);
	printf (", \"entry\": ");
	if (entry && !closed)
	{
		printf ("[");
		print_hex (entry->BaseStr);
		printf (", %d, %s]", entry->CursorPos, entry->JoystickMode ? "true" : "false");
	}
	else
		printf ("null");
	printf (", \"sounds\": [%s], \"events\": [%s]", sounds, events);
#ifdef RECORD_DRAW
	printf (", \"draw\": [%.*s]", (int) drawn.len, drawn.len ? drawn.s : "");
	drawn.len = 0;
#endif
	printf ("}\n");
	sounds[0] = events[0] = '\0';
}

/* The next step taken for a turn, the last one's outcome recorded. Once
 * the screen is aborted the turns that end it take none. */
static void
next_turn (void)
{
	char *tok;
	struct step *s;
	if (GLOBAL (CurrentActivity) & CHECK_ABORT)
		return;
	emit (0);
	if (next_step == num_steps)
	{
		fprintf (stderr, "the steps ran out with the screen open\n");
		exit (3);
	}
	s = &steps[next_step++];
	now = s->t;
	for (tok = strtok (s->events, " "); tok; tok = strtok (NULL, " "))
	{
		int mask = atoi (tok + 1);
		if (tok[0] == 'c')
			type_char ((UniChar) strtoul (tok + 2, NULL, 16));
		if (tok[0] == '+' || tok[0] == '=')
			key_down (mask);
		if (tok[0] == '-' || tok[0] == '=')
			key_up (mask);
#ifdef RECORD_DRAW
		if (tok[0] == 'n')
			from_elsewhere (tok);
#endif
	}
	if (s->abort)
		GLOBAL (CurrentActivity) |= CHECK_ABORT;
}

/* gameinp.c's MenuKeysToSoundFlags. */
static MENU_SOUND_FLAGS
sound_flags (void)
{
	static const struct { int key; MENU_SOUND_FLAGS flag; } of[] = {
		{ KEY_MENU_UP, MENU_SOUND_UP }, { KEY_MENU_DOWN, MENU_SOUND_DOWN }, { KEY_MENU_LEFT, MENU_SOUND_LEFT },
		{ KEY_MENU_RIGHT, MENU_SOUND_RIGHT }, { KEY_MENU_SELECT, MENU_SOUND_SELECT },
		{ KEY_MENU_CANCEL, MENU_SOUND_CANCEL }, { KEY_MENU_SPECIAL, MENU_SOUND_SPECIAL },
		{ KEY_MENU_PAGE_UP, MENU_SOUND_PAGEUP }, { KEY_MENU_PAGE_DOWN, MENU_SOUND_PAGEDOWN },
		{ KEY_MENU_DELETE, MENU_SOUND_DELETE }, { KEY_MENU_BACKSPACE, MENU_SOUND_DELETE },
	};
	MENU_SOUND_FLAGS f = MENU_SOUND_NONE;
	size_t i;
	for (i = 0; i < sizeof of / sizeof of[0]; ++i)
		if (PulsedInputState.menu[of[i].key])
			f |= of[i].flag;
	return f;
}

/* gameinp.c's DoInput, a turn a step. */
void
__wrap_DoInput (void *pInputState, BOOLEAN resetInput)
{
	static int depth;   /* the ship pick runs in the grid's turn, the text entry too */
	int naming = pInputState != pMeleeState;
	++depth;
	if (naming)
		entry = pInputState;
	if (resetInput)
		FlushInput ();
	do
	{
		MENU_SOUND_FLAGS f, s0, s1;
		next_turn ();
		UpdateInputState ();
		f = sound_flags ();
		GetMenuSounds (&s0, &s1);
		if (f & (s0 | s1))
			PlayMenuSound ((f & s1) ? MENU_SOUND_SUCCESS : MENU_SOUND_MOVE);
	} while ((*(BOOLEAN (**) (void *)) pInputState) (pInputState));
	if (resetInput)
		FlushInput ();
	if (naming)
		entry = NULL;
	if (--depth == 0)
		emit (1);
}

BOOLEAN __real_AnyButtonPress (BOOLEAN CheckSpecial);

BOOLEAN
__wrap_AnyButtonPress (BOOLEAN CheckSpecial)
{
	next_turn ();
	return __real_AnyButtonPress (CheckSpecial);
}

int
main (int argc, char *argv[])
{
	static char line[65536];

#ifdef RECORD_DRAW
	if (argc != 4)
		return 1;
	read_names (argv[2]);
	{
		int i;
		for (i = 0; i < GAMESTR_COUNT; ++i)
			if (i < MELEE_STRING_BASE + 4 || i > MELEE_STRING_BASE + 8)
			{
				char name[16];
				snprintf (name, sizeof name, "{gs:%d}", i);
				SetAbsStringTableIndex (GameStrings, i)->data = strdup (name);
			}
	}
#else
	if (argc != 3)
		return 1;
	read_names (argv[2]);
	SetAbsStringTableIndex (GameStrings, MELEE_STRING_BASE + 0)->data = "{Empty}";
	SetAbsStringTableIndex (GameStrings, MELEE_STRING_BASE + 2)->data = "{Team}";
#endif
	while (fgets (line, sizeof line, stdin))
	{
		char kind[16];
		unsigned long t;
		int n = 0;
		line[strcspn (line, "\n")] = '\0';
		if (num_steps == MAX_STEPS || sscanf (line, "%15s %lu%n", kind, &t, &n) != 2)
		{
			fprintf (stderr, "bad step %s\n", line);
			return 1;
		}
		steps[num_steps].abort = !strcmp (kind, "abort");
		steps[num_steps].t = t;
		steps[num_steps++].events = strdup (line + n);
	}
	if (!open_config (argv[1]))
		return 1;

	LoadMasterShipList (NULL);
#ifdef RECORD_DRAW
	read_pictures (argv[3]);
#endif
	SetDefaultMenuRepeatDelay ();   /* restart.c's, which opens the melee */
	Melee ();
	if (next_step != num_steps)
	{
		fprintf (stderr, "the screen closed with %d steps left\n", num_steps - next_step);
		return 3;
	}
	return 0;
}

#endif  /* !MELEE_PICK */
