/*
 * Attack on Crateris: record what UQM's credits do (credits.c's Credits,
 * with the out-takes over them or without), for the C# port
 * (docs/plans/endgame.md, item 10), as golden/presentation.c records the
 * slide shows.
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 *
 * UQM's credits.c is included here whole and linked with the string table
 * loader (libs/strings: getstr.c, strings.c, sfileins.c, over the C
 * library's files, golden/uio_files.c). Everything else it calls is this
 * program's, and records itself with the program's clock, in UQM's ticks
 * (ONE_SECOND 840), starting at 0 as Credits starts:
 *
 *   - the clock moves only in SleepThread and SleepThreadUntil (TaskSwitch
 *     takes no time), so the times are UQM's own arithmetic: the input
 *     loop's passes ONE_SECOND / 36 apart (DoCreditsInput), each pass
 *     calling the input callback (credits.c's on_input_frame, so
 *     processCreditsFrame) before the input function, as gameinp.c's
 *     DoInput does; FadeScreen's and FadeMusic's times as cmap.c and
 *     sound.c give them (a fade of music is accepted with none playing);
 *   - the input loop is gameinp.c's DoInput without its sounds: FlushInput
 *     as a resetting loop starts and ends, and before each pass the keys
 *     pressed by then (each once, at its time) are that pass's
 *     PulsedInputState; a flush forgets the keys pressed by then;
 *   - the fonts: the three credits fonts' Leading and the width TextRect
 *     gives " " (the only text credits.c measures), given by the recorder
 *     from UQM's own gfxload.c and font.c (golden/fonts.c); font_DrawText
 *     records each line's string, baseline, alignment and font, where the
 *     port's UqmFont draws it (tests/golden/fonts.json checks UqmFont
 *     against UQM's TextRect and _text_blt);
 *   - the frames: each frame made is numbered as it's made (the screen 0);
 *     DrawStamp records what lands on the screen, and the stamps onto the
 *     prepared frame (CreditsFrame) are recorded together, as one
 *     "render", with the scroll's state then (credits.c's own statics);
 *   - the out-takes: InitCommunication is a stand-in for comm.c's run of
 *     an out-take, its time as UQM's loops spend it, its input loops
 *     calling the callback as UQM's do (below); what the talks themselves
 *     do is tests/golden/talks-*.json's.
 *
 * The out-take's stand-in (comm.c's InitCommunication and HailAlien, for a
 * talk whose init picks peace on WON_LAST_BATTLE and whose Intro says its
 * lines and returns): HailAlien sets CommWndRect's height to the race's
 * window's (given; its width SIS_SCREEN_WIDTH, as every talk leaves it,
 * so the window before the first out-take is never drawn: its height
 * isn't needed), then its input loop (DoInput, not resetting) runs
 * DoCommunication; its first pass (the callback first) plays the lines
 * (AlienTalkSegue: CommIntroTransition's ScreenTransition, ONE_SECOND *
 * 31 / 60 in ONE_SECOND / 100 sleeps, then TalkSegue's loop, DoTalkSegue:
 * a pass every ONE_SECOND / 60 until a pass finds the lines over, cancel
 * ending them at once (JumpTrack), left a page back (FastReverse_Page:
 * find_prev_page (cur_sub_chunk), the page before the one playing from
 * its start, the first again from the first, or the last page once
 * they're over, cur_sub_chunk NULL then), right a page on
 * (FastForward_Page: the next page from its start, or past the end from
 * the last; either seeks, so the pass after is the one that can find
 * them over)); the second pass (the callback first) is the last replay
 * (DoLastReplay: a pass every COMM_ANIM_RATE until one comes after its
 * time-out, FadeMusic (0, ONE_SECOND * 3) + ONE_SECOND / 60; left there
 * is SelectReplay: TalkSegue (0), the lines' loop again, rewinding on its
 * first pass (FastReverse_Page with the lines over: their last page
 * alone), until they're over again (cancel, left and right as before, a
 * left there going back a page from the one playing), and only then the
 * time-out set again, FadeMusic (0, ONE_SECOND * 2) + ONE_SECOND / 60),
 * then DoCommunication's last wait, SleepThreadUntil (FadeMusic
 * (NORMAL_VOLUME, 0) + ONE_SECOND / 60). The Zoq-Fot-Pik's Intro plays
 * its lines itself (ZFPTalkSegue), before the input loop, whose first
 * pass is then the last replay. Each out-take's pages are given (as
 * many as its lines' subtitle pages, the recorder says how many) with
 * the ticks each takes (made up); the talking animation's transitions
 * (TalkSegue's waits for the intro and back to silent, in COMM_ANIM_RATE
 * sleeps with no input callback) take no time, as the port has them.
 *
 * Input (stdin), one item per line:
 *   "outtakes" (Credits (TRUE)) or "plain" (Credits (FALSE));
 *   the credits' string table file (credits.credits's);
 *   the background's size: "W H";
 *   the fonts, by size: "13 LEADING SPACE 17 LEADING SPACE 45 LEADING SPACE";
 *   the keys: "TIME:KEY ..." (KEY cancel, select, up, down, left, right:
 *     each pressed once at TIME) or "-";
 *   for each of the fifteen out-takes: "HEIGHT PAGE ...", its window's
 *     height and the ticks each page of its lines takes.
 * Paths are relative to the current directory, the content's files there.
 *
 * Output: a JSON array of the calls, each [TIME, NAME, ...]:
 *   [t, "load", strings]              the string table loaded
 *   [t, "music", res]                 LoadMusic; [t, "playmusic"] PlayMusic
 *   [t, "fade", kind, ticks]          FadeScreen: "black", "color", "white"
 *   [t, "background"]                 the background stamped on the screen
 *   [t, "frame", id, w, h]            a frame made (CreateDrawable)
 *   [t, "text", id, string, x, y, align, size]
 *                                     font_DrawText into frame id: the
 *                                     baseline, align 0 left, 1 center, 2
 *                                     right, the font's size (13, 17, 45)
 *   [t, "free", id]                   a frame destroyed
 *   [t, "render", ofs, rate, running, [[id, y], ...], [x, y, w, h] or null]
 *                                     RenderCreditsScreen onto CreditsFrame:
 *                                     the background, then each text frame
 *                                     stamped at y, the out-takes' window
 *                                     cut out (TRANS_COLOR) or not; ofs
 *                                     curFrameOfs, rate CreditsRate,
 *                                     running CreditsRunning as it renders
 *   [t, "show"]                       CreditsFrame stamped on the screen
 *                                     (the last render)
 *   [t, "outtake", conversation, height]   InitCommunication starts one
 *   [t, "lines"]                      its lines start
 *   [t, "talked"]                     its talk's loop ends
 *   [t, "skip"], [t, "replay"], [t, "forward"]
 *                                     cancel, left or right in an
 *                                     out-take's lines (or left in its
 *                                     last replay)
 *   [t, "replayed"]                   the last replay's lines' loop ends
 *   [t, "outtakeend"]                 InitCommunication returns
 *   [t, "key", key], [t, "flushed", key]
 *   [t, "over"]                       Credits returns
 *   [t, "m:play", music, loop], [t, "m:stop"], [t, "m:fade", volume, ticks],
 *   [t, "m:volume", volume]           the music's calls (stage 6c item 5):
 *                                     PlayMusic (the credits' resource, or
 *                                     "song", the out-take's), StopMusic,
 *                                     FadeMusic (0 ticks sets the volume
 *                                     at once), SetMusicVolume; the
 *                                     out-takes' are comm.c's as the
 *                                     stand-in runs it (its song played as
 *                                     the lines start, at BACKGROUND_VOL,
 *                                     raised as they end, lowered again by
 *                                     a replay, stopped as it ends), with
 *                                     usingSpeech FALSE; kept apart by the
 *                                     recorder (the scenario's music)
 */

#include "uqm/credits.c"

#include "libs/graphics/drawable.h"
#include "uqm/controls.h"
#include <stdarg.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <ctype.h>

/* comm.c's rate for its animations' loops (DoLastReplay). */
#define COMM_ANIM_RATE (ONE_SECOND / 40)

GLOBDATA GlobData;
CONTROLLER_INPUT_STATE PulsedInputState;
const char *_cur_resfile_name;
CONTEXT ScreenContext;
RECT CommWndRect;
BOOLEAN sliderDisabled, oscillDisabled;
BOOLEAN optSubtitles;
int ScreenWidth = 320, ScreenHeight = 240;

/* ------------------------------------------------------------ the log */

static TimeCount now;
static int first = 1;
static void flush_render (void);

static void
emit (const char *fmt, va_list ap)
{
	printf ("%s[%u, ", first ? "" : ",\n", (unsigned) now);
	first = 0;
	vprintf (fmt, ap);
	putchar (']');
}

static void
call (const char *fmt, ...)
{
	va_list ap;
	flush_render ();
	va_start (ap, fmt);
	emit (fmt, ap);
	va_end (ap);
}

/* A string: each byte as the character of its number, escaped. */
static const char *
jstr (const char *s)
{
	static char b[4][8192];
	static int n;
	char *start = b[n++ % 4], *o = start, *e = start + 8192 - 8;
	const unsigned char *p = (const unsigned char *) s;
	*o++ = '"';
	for (; *p && o < e; ++p)
	{
		if (*p == '"' || *p == '\\')
		{
			*o++ = '\\';
			*o++ = (char) *p;
		}
		else if (*p < 0x20 || *p >= 0x7f)
			o += sprintf (o, "\\u%04x", *p);
		else
			*o++ = (char) *p;
	}
	*o++ = '"';
	*o = '\0';
	return start;
}

/* ------------------------------------------------------------ the clock */

TimeCount GetTimeCounter (void) { return now; }
void SleepThread (TimePeriod t) { now += t; }
void SleepThreadUntil (TimeCount t) { if (t > now) now = t; }
void TaskSwitch (void) {}

DWORD
FadeScreen (ScreenFadeType fadeType, SIZE TimeInterval)
{
	const char *kind;
	switch (fadeType)
	{
	case FadeAllToBlack: case FadeSomeToBlack: kind = "black"; break;
	case FadeAllToColor: case FadeSomeToColor: kind = "color"; break;
	case FadeAllToWhite: case FadeSomeToWhite: kind = "white"; break;
	default: return now;
	}
	call ("\"fade\", \"%s\", %d", kind, (int) TimeInterval);
	return TimeInterval <= 0 ? now : now + TimeInterval + 1;
}
void FlushColorXForms (void) {}
void FlushGraphics (void) {}

/* sound.c's FadeMusic: a fade of any length is accepted, music or not; a
 * fade of 0 is refused (SetMusicStreamFade) and gives now. The music's
 * calls (stage 6c item 5) are recorded as "m:..." calls, which the
 * recorder keeps apart from the rest: "m:play" (the music: the credits'
 * resource, or "song" for the out-take's song; whether it loops),
 * "m:stop", "m:fade" (the volume and the ticks; 0 ticks sets the volume
 * at once), "m:volume" (SetMusicVolume). */
DWORD
FadeMusic (BYTE end_vol, SIZE TimeInterval)
{
	if (TimeInterval < 0)
		TimeInterval = 0;
	call ("\"m:fade\", %d, %d", (int) end_vol, (int) TimeInterval);
	return TimeInterval ? now + TimeInterval + 1 : now;
}

void
SetMusicVolume (COUNT Volume)
{
	call ("\"m:volume\", %d", (int) Volume);
}

/* comm.c's volumes, without the voices (usingSpeech FALSE: the base content). */
#define FOREGROUND_VOL NORMAL_VOLUME
#define BACKGROUND_VOL NORMAL_VOLUME

/* The credits' music (its resource) is MUSIC_REF 1; the out-take's song, 2. */
static char credits_music[256];
#define SONG_REF ((MUSIC_REF) 2)

MUSIC_REF
LoadMusicInstance (RESOURCE res)
{
	call ("\"music\", %s", jstr (res));
	snprintf (credits_music, sizeof credits_music, "%s", res);
	return (MUSIC_REF) 1;
}
void
PlayMusic (MUSIC_REF m, BOOLEAN c, BYTE p)
{
	(void) p;
	if (m == SONG_REF)
		call ("\"m:play\", \"song\", %d", c ? 1 : 0);
	else
	{
		call ("\"playmusic\"");
		call ("\"m:play\", %s, %d", jstr (credits_music), c ? 1 : 0);
	}
}
void StopMusic (void) { call ("\"m:stop\""); }
BOOLEAN DestroyMusic (MUSIC_REF m) { (void) m; return TRUE; }
void SetMenuSounds (MENU_SOUND_FLAGS s0, MENU_SOUND_FLAGS s1) { (void) s0; (void) s1; }
void SetCommIntroMode (CommIntroMode m, TimeCount t) { (void) m; (void) t; }

/* ------------------------------------------------------------ frames and contexts */

typedef struct
{
	FRAME fg;
	FONT font;
	Color fgColor, bgColor;
} CTX;

static CTX screen_ctx, *cur = &screen_ctx;
static FRAME_DESC *frames[65536];
static int frame_n;
static FRAME screen_frame;
static FRAME credits_back;

static int
frame_id (FRAME f)
{
	int i;
	for (i = 0; i < frame_n; ++i)
		if (frames[i] == f)
			return i;
	return -1;
}

static FRAME
new_frame (int w, int h, int log)
{
	DRAWABLE_DESC *d = calloc (1, sizeof *d);
	d->MaxIndex = 0;
	d->Frame = calloc (1, sizeof (FRAME_DESC));
	d->Frame->parent = d;
	d->Frame->Bounds.width = w;
	d->Frame->Bounds.height = h;
	frames[frame_n] = d->Frame;
	if (log)
		call ("\"frame\", %d, %d, %d", frame_n, w, h);
	frame_n++;
	return d->Frame;
}

DRAWABLE
CreateDrawable (CREATE_FLAGS CreateFlags, SIZE width, SIZE height, COUNT num_frames)
{
	(void) CreateFlags;
	(void) num_frames;
	return new_frame (width, height, 1)->parent;
}
FRAME CaptureDrawable (DRAWABLE d) { return d ? d->Frame : NULL; }
DRAWABLE ReleaseDrawable (FRAME f) { return f ? f->parent : NULL; }

BOOLEAN
DestroyDrawable (DRAWABLE d)
{
	int id;
	if (!d)
		return FALSE;
	id = frame_id (d->Frame);
	if (id >= 0)
	{
		call ("\"free\", %d", id);
		frames[id] = NULL;
	}
	return TRUE;
}

BOOLEAN
GetFrameRect (FRAME f, RECT *r)
{
	r->corner.x = 0;
	r->corner.y = 0;
	r->extent = f->Bounds;
	return TRUE;
}
void SetFrameTransparentColor (FRAME f, Color c) { (void) f; (void) c; }

CONTEXT CreateContextAux (void) { return (CONTEXT) calloc (1, sizeof (CTX)); }
BOOLEAN DestroyContext (CONTEXT c) { free (c); return TRUE; }
CONTEXT SetContext (CONTEXT c) { CTX *old = cur; cur = (CTX *) c; return (CONTEXT) old; }
FRAME SetContextFGFrame (FRAME f) { FRAME old = cur->fg; cur->fg = f; return old; }
FRAME GetContextFGFrame (void) { return cur->fg; }
Color SetContextForeGroundColor (Color c) { Color old = cur->fgColor; cur->fgColor = c; return old; }
Color SetContextBackGroundColor (Color c) { Color old = cur->bgColor; cur->bgColor = c; return old; }
BOOLEAN SetContextClipRect (RECT *r) { (void) r; return TRUE; }

/* The screen's clip rectangle (the whole screen; credits.c sets none). */
BOOLEAN
GetContextClipRect (RECT *r)
{
	r->corner.x = 0;
	r->corner.y = 0;
	r->extent.width = ScreenWidth;
	r->extent.height = ScreenHeight;
	return TRUE;
}
void ClearDrawable (void) {}

/* RenderCreditsScreen's stamps onto CreditsFrame, kept and recorded as one
 * call when anything else is recorded. */
static int render_open, render_n, render_hole, render_ofs, render_rate, render_running;
static int render_ids[64], render_ys[64];
static RECT render_rect;
static TimeCount render_time;

static void
flush_render (void)
{
	int i;
	TimeCount t = now;
	if (!render_open)
		return;
	render_open = 0;
	now = render_time;
	printf ("%s[%u, \"render\", %d, %d, %d, [", first ? "" : ",\n", (unsigned) now, render_ofs, render_rate,
			render_running);
	first = 0;
	for (i = 0; i < render_n; ++i)
		printf ("%s[%d, %d]", i ? ", " : "", render_ids[i], render_ys[i]);
	if (render_hole)
		printf ("], [%d, %d, %d, %d]]", render_rect.corner.x, render_rect.corner.y, render_rect.extent.width,
				render_rect.extent.height);
	else
		printf ("], null]");
	now = t;
}

void
DrawStamp (STAMP *s)
{
	if (cur->fg == screen_frame)
	{
		if (s->frame == credits_back)
			call ("\"background\"");
		else if (s->frame == CreditsFrame)
			call ("\"show\"");
		else
			call ("\"stamp\", %d", frame_id (s->frame));
	}
	else if (cur->fg == CreditsFrame)
	{
		if (s->frame == credits_back)
		{
			flush_render ();
			render_open = 1;
			render_n = 0;
			render_hole = 0;
			render_time = now;
			render_ofs = curFrameOfs;
			render_rate = CreditsRate;
			render_running = CreditsRunning ? 1 : 0;
		}
		else if (render_n < 64)
		{
			render_ids[render_n] = frame_id (s->frame);
			render_ys[render_n++] = s->origin.y;
		}
	}
}

void
DrawFilledRectangle (RECT *r)
{
	if (cur->fg == CreditsFrame && render_open)
	{
		render_hole = 1;
		render_rect = *r;
	}
}

/* ------------------------------------------------------------ fonts */

typedef struct
{
	int size, leading, space;
} CREDITS_FONT;

static CREDITS_FONT fonts[3];

void *
LoadGraphicInstance (RESOURCE res)
{
	int i;
	if (strcmp (res, CREDITS_BACK_ANIM) == 0)
		return credits_back->parent;
	for (i = 0; i < 3; ++i)
		if (strcmp (res, CreditsFont[i].res) == 0)
			return &fonts[i];
	return NULL;
}

FONT SetContextFont (FONT f) { FONT old = cur->font; cur->font = f; return old; }
BOOLEAN DestroyFont (FONT f) { (void) f; return TRUE; }

BOOLEAN
GetContextFontLeading (SIZE *h)
{
	*h = cur->font ? ((CREDITS_FONT *) cur->font)->leading : 0;
	return cur->font != 0;
}

/* TextRect: credits.c measures only " " at its baseline, left aligned. */
BOOLEAN
TextRect (TEXT *t, RECT *r, BYTE *d)
{
	(void) d;
	if (strcmp (t->pStr, " ") || t->align != ALIGN_LEFT || !cur->font)
	{
		fprintf (stderr, "TextRect of %s\n", t->pStr);
		exit (3);
	}
	r->corner.x = t->baseline.x;
	r->corner.y = t->baseline.y;
	r->extent.width = ((CREDITS_FONT *) cur->font)->space;
	r->extent.height = 0;
	return TRUE;
}

void
font_DrawText (TEXT *t)
{
	call ("\"text\", %d, %s, %d, %d, %d, %d", frame_id (cur->fg), jstr (t->pStr), t->baseline.x, t->baseline.y,
			(int) t->align, cur->font ? ((CREDITS_FONT *) cur->font)->size : 0);
}

/* ------------------------------------------------------------ strings */

static char credits_file[256];

const char *
res_GetResourceType (RESOURCE res)
{
	return strcmp (res, CREDITS_STRTAB) == 0 ? "STRTAB" : NULL;
}

STRING_TABLE
LoadStringTableInstance (RESOURCE res)
{
	STRING_TABLE t;
	(void) res;
	t = LoadStringTableFile (contentDir, credits_file);
	call ("\"load\", %d", t ? (int) GetStringTableCount (CaptureStringTable (t)) : -1);
	return t;
}

char *
strupr (char *str)
{
	char *s;
	for (s = str; *s; ++s)
		*s = toupper ((unsigned char) *s);
	return str;
}

/* unicode.c's utf8StringCopy, as it is. */
unsigned char *
utf8StringCopy (char *dst, size_t size, const char *src)
{
	if (size == 0)
		return 0;
	strncpy ((char *) dst, (const char *) src, size);
	dst[size - 1] = '\0';
	return (unsigned char *) dst;
}

/* ------------------------------------------------------------ input */

enum { K_CANCEL, K_SELECT, K_UP, K_DOWN, K_LEFT, K_RIGHT, K_COUNT };
static const char *const key_names[] = { "cancel", "select", "up", "down", "left", "right" };
static const int key_menu[] = { KEY_MENU_CANCEL, KEY_MENU_SELECT, KEY_MENU_UP, KEY_MENU_DOWN, KEY_MENU_LEFT,
		KEY_MENU_RIGHT };
static struct { TimeCount at; int key; } keys[1024];
static int key_n;

static void
take_keys (int flush)
{
	int i, j;
	for (i = j = 0; i < key_n; ++i)
	{
		if (keys[i].at <= now)
		{
			if (flush)
				call ("\"flushed\", \"%s\"", key_names[keys[i].key]);
			else
			{
				call ("\"key\", \"%s\"", key_names[keys[i].key]);
				PulsedInputState.menu[key_menu[keys[i].key]] = 1;
			}
			continue;
		}
		keys[j++] = keys[i];
	}
	key_n = j;
}

void
FlushInput (void)
{
	memset (&PulsedInputState, 0, sizeof PulsedInputState);
	take_keys (1);
}

static InputFrameCallback *input_callback;

InputFrameCallback *
SetInputCallback (InputFrameCallback *callback)
{
	InputFrameCallback *old = input_callback;
	input_callback = callback;
	return old;
}

typedef struct { BOOLEAN (*InputFunc) (void *pInputState); } INPUT_STATE_DESC;

/* gameinp.c's DoInput, its sounds left out. */
void
DoInput (void *pInputState, BOOLEAN resetInput)
{
	if (resetInput)
		FlushInput ();
	do
	{
		TaskSwitch ();
		memset (&PulsedInputState, 0, sizeof PulsedInputState);
		take_keys (0);
		if (input_callback)
			input_callback ();
	} while (((INPUT_STATE_DESC *) pInputState)->InputFunc (pInputState));
	if (resetInput)
		FlushInput ();
}

/* ------------------------------------------------------------ the out-takes */

#define MAX_PAGES 64
static struct { int height, pages, page[MAX_PAGES]; } outtakes[NUM_OUTTAKES];
static int outtake_n;

static const char *
conversation_name (CONVERSATION c)
{
	switch (c)
	{
	case ZOQFOTPIK_CONVERSATION: return "ZOQFOTPIK_CONVERSATION";
	case TALKING_PET_CONVERSATION: return "TALKING_PET_CONVERSATION";
	case ORZ_CONVERSATION: return "ORZ_CONVERSATION";
	case UTWIG_CONVERSATION: return "UTWIG_CONVERSATION";
	case THRADD_CONVERSATION: return "THRADD_CONVERSATION";
	case SUPOX_CONVERSATION: return "SUPOX_CONVERSATION";
	case SYREEN_CONVERSATION: return "SYREEN_CONVERSATION";
	case SHOFIXTI_CONVERSATION: return "SHOFIXTI_CONVERSATION";
	case PKUNK_CONVERSATION: return "PKUNK_CONVERSATION";
	case YEHAT_CONVERSATION: return "YEHAT_CONVERSATION";
	case DRUUGE_CONVERSATION: return "DRUUGE_CONVERSATION";
	case URQUAN_CONVERSATION: return "URQUAN_CONVERSATION";
	case VUX_CONVERSATION: return "VUX_CONVERSATION";
	case BLACKURQ_CONVERSATION: return "BLACKURQ_CONVERSATION";
	case ARILOU_CONVERSATION: return "ARILOU_CONVERSATION";
	default: return "?";
	}
}

/* The lines of the out-take playing: when they started (LinesStart) and
 * end (LinesEnd), page by page. */
static int cur_outtake;
static TimeCount LinesStart, LinesEnd;

static int
lines_ticks (void)
{
	int i, t = 0;
	for (i = 0; i < outtakes[cur_outtake].pages; ++i)
		t += outtakes[cur_outtake].page[i];
	return t;
}

static void lines_play (void) { LinesStart = now; LinesEnd = now + lines_ticks (); }
static void lines_end (void) { LinesEnd = now; }
static int lines_playing (void) { return now < LinesEnd; }

/* The page playing (0 on), or -1 once they're over (cur_sub_chunk NULL),
 * and where it starts in the lines, in ticks. */
static int
lines_page (int *start)
{
	int k, end = 0;
	*start = 0;
	if (!lines_playing ())
		return -1;
	for (k = 0; k < outtakes[cur_outtake].pages; ++k)
	{
		*start = end;
		end += outtakes[cur_outtake].page[k];
		if ((int) (now - LinesStart) < end)
			break;
	}
	return k;
}

/* FastReverse_Page (find_prev_page (cur_sub_chunk)): the page before the
 * one playing from its start, the first again from the first; once
 * they're over (cur_sub_chunk NULL), the last page. */
static void
lines_back (void)
{
	int k, start, n = outtakes[cur_outtake].pages;
	k = lines_page (&start);
	if (k < 0)
		k = n - 1;
	else if (k > 0)
		--k;
	for (start = 0, n = 0; n < k; ++n)
		start += outtakes[cur_outtake].page[n];
	LinesStart = now - start;
	LinesEnd = LinesStart + lines_ticks ();
}

/* FastForward_Page: the next page from its start, or the end from the
 * last (or once they're over). */
static void
lines_forward (void)
{
	int k, end = 0;
	if (!lines_playing ())
		return;
	for (k = 0; k < outtakes[cur_outtake].pages; ++k)
	{
		end += outtakes[cur_outtake].page[k];
		if ((int) (now - LinesStart) < end)
			break;
	}
	if (k + 1 >= outtakes[cur_outtake].pages)
		lines_end ();
	else
	{
		LinesStart = now - end;
		LinesEnd = LinesStart + lines_ticks ();
	}
}

typedef struct
{
	BOOLEAN (*InputFunc) (void *pInputState);
	TimeCount NextTime, TimeOut;
	BOOLEAN rewind, seeking;
} TALK_STATE;

static BOOLEAN finished;

/* DoTalkSegue: cancel ends the lines at once (JumpTrack); right a page on,
 * left (or the rewind TalkSegue (0) asks for) a page back, either
 * seeking; a pass that finds them over (not seeking) ends the loop after
 * its sleep. */
static BOOLEAN
talk_segue (void *p)
{
	TALK_STATE *s = p;
	BOOLEAN ended;
	if (PulsedInputState.menu[KEY_MENU_CANCEL])
	{
		call ("\"skip\"");
		lines_end ();
		return FALSE;
	}
	if (PulsedInputState.menu[KEY_MENU_RIGHT])
	{
		call ("\"forward\"");
		lines_forward ();
		s->seeking = TRUE;
	}
	else if (PulsedInputState.menu[KEY_MENU_LEFT] || s->rewind)
	{
		if (!s->rewind)
			call ("\"replay\"");
		s->rewind = FALSE;
		lines_back ();
		s->seeking = TRUE;
	}
	else if (s->seeking)
		s->seeking = FALSE;
	ended = !s->seeking && !lines_playing ();
	SleepThreadUntil (s->NextTime);
	s->NextTime = GetTimeCounter () + ONE_SECOND / 60;
	return !ended;
}

/* TalkSegue's loop; rewinding (TalkSegue (0)) plays the lines again first. */
static void
talk_loop (BOOLEAN rewind)
{
	TALK_STATE ts;
	memset (&ts, 0, sizeof ts);
	ts.InputFunc = talk_segue;
	ts.rewind = rewind;
	DoInput (&ts, FALSE);
}

/* AlienTalkSegue's first time: CommIntroTransition (ScreenTransition), then TalkSegue. */
static void
alien_talk_segue (void)
{
	TimeCount start = now;
	int amount = 0;
	while (amount < 255)
	{
		int a;
		SleepThread (ONE_SECOND / 100);
		a = (now - start) * 255 / (ONE_SECOND * 31 / 60);
		amount = a > 255 ? 255 : a;
	}
	/* AlienTalkSegue's first time: the song, at BACKGROUND_VOL. */
	PlayMusic (SONG_REF, TRUE, 1);
	SetMusicVolume (BACKGROUND_VOL);
	call ("\"lines\"");
	lines_play ();
	talk_loop (FALSE);
	call ("\"talked\"");
	finished = TRUE;
	FadeMusic (FOREGROUND_VOL, ONE_SECOND);
}

/* DoLastReplay: cancel does nothing on WON_LAST_BATTLE; left is
 * SelectReplay (the lines' last page played again, to their end), then
 * the time-out set again. */
static BOOLEAN
last_replay (void *p)
{
	TALK_STATE *s = p;
	if (GetTimeCounter () > s->TimeOut)
		return FALSE;
	if (PulsedInputState.menu[KEY_MENU_LEFT])
	{
		call ("\"replay\"");
		FadeMusic (BACKGROUND_VOL, ONE_SECOND);   /* SelectReplay */
		talk_loop (TRUE);
		call ("\"replayed\"");
		s->TimeOut = FadeMusic (0, ONE_SECOND * 2) + ONE_SECOND / 60;
	}
	SleepThreadUntil (s->NextTime);
	s->NextTime = GetTimeCounter () + COMM_ANIM_RATE;
	return TRUE;
}

/* DoCommunication: the lines (unless the Intro played them), then the last
 * replay and the last wait. */
static BOOLEAN
communication (void *p)
{
	TALK_STATE replay;
	(void) p;
	if (!finished)
	{
		alien_talk_segue ();
		return TRUE;
	}
	memset (&replay, 0, sizeof replay);
	replay.InputFunc = last_replay;
	replay.TimeOut = FadeMusic (0, ONE_SECOND * 3) + ONE_SECOND / 60;
	DoInput (&replay, FALSE);
	StopMusic ();
	SleepThreadUntil (FadeMusic (NORMAL_VOLUME, 0) + ONE_SECOND / 60);
	return FALSE;
}

COUNT
InitCommunication (CONVERSATION which_comm)
{
	struct { BOOLEAN (*InputFunc) (void *pInputState); } es = { communication };
	int i = outtake_n++;
	CommWndRect.extent.width = SIS_SCREEN_WIDTH;
	CommWndRect.extent.height = outtakes[i].height;
	call ("\"outtake\", \"%s\", %d", conversation_name (which_comm), outtakes[i].height);
	cur_outtake = i;
	finished = FALSE;
	LinesStart = LinesEnd = now;
	if (which_comm == ZOQFOTPIK_CONVERSATION)
		alien_talk_segue ();   /* ZFPTalkSegue in its Intro */
	DoInput (&es, FALSE);
	call ("\"outtakeend\"");
	return 0;
}

/* ------------------------------------------------------------ the run */

static void
read_line (char *buf, int size)
{
	if (!fgets (buf, size, stdin))
		buf[0] = '\0';
	buf[strcspn (buf, "\r\n")] = '\0';
}

int
main (void)
{
	static char line[65536];
	char *tok;
	int i, w, h, with;

	read_line (line, sizeof line);
	with = strcmp (line, "outtakes") == 0;
	read_line (credits_file, sizeof credits_file);
	read_line (line, sizeof line);
	if (sscanf (line, "%d %d", &w, &h) != 2)
		return 2;
	screen_frame = new_frame (ScreenWidth, ScreenHeight, 0);
	credits_back = new_frame (w, h, 0);
	screen_ctx.fg = screen_frame;
	ScreenContext = (CONTEXT) &screen_ctx;
	read_line (line, sizeof line);
	if (sscanf (line, "%d %d %d %d %d %d %d %d %d", &fonts[0].size, &fonts[0].leading, &fonts[0].space,
			&fonts[1].size, &fonts[1].leading, &fonts[1].space, &fonts[2].size, &fonts[2].leading,
			&fonts[2].space) != 9)
		return 2;
	read_line (line, sizeof line);
	if (strcmp (line, "-"))
		for (tok = strtok (line, " "); tok && key_n < 1024; tok = strtok (NULL, " "))
		{
			char name[32];
			unsigned at;
			if (sscanf (tok, "%u:%31s", &at, name) != 2)
				return 2;
			for (i = 0; i < K_COUNT && strcmp (name, key_names[i]); ++i)
				;
			if (i == K_COUNT)
				return 2;
			keys[key_n].at = at;
			keys[key_n++].key = i;
		}
	for (i = 0; i < NUM_OUTTAKES; ++i)
	{
		read_line (line, sizeof line);
		tok = strtok (line, " ");
		if (!tok)
			return 2;
		outtakes[i].height = atoi (tok);
		while ((tok = strtok (NULL, " ")) && outtakes[i].pages < MAX_PAGES)
			outtakes[i].page[outtakes[i].pages++] = atoi (tok);
		if (outtakes[i].pages == 0)
			return 2;
	}
	/* HailAlien's CommWndRect as the last talk left it: SIS_SCREEN_WIDTH
	 * wide (its height is the next out-take's before it's drawn). */
	CommWndRect.extent.width = SIS_SCREEN_WIDTH;
	GLOBAL (CurrentActivity) = WON_LAST_BATTLE;

	printf ("[\n");
	now = 0;
	Credits (with);
	call ("\"over\"");
	printf ("\n]\n");
	return 0;
}
