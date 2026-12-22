/*
 * Attack on Crateris: record how UQM's track player cuts a talk's speech
 * into pages (SpliceTrack, SpliceMultiTrack), and what its oscilloscope
 * draws (GraphForegroundStream), for the C# port (stage 6c item 8).
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 *
 * Built by tools/extract/golden_uqm.py around UQM's own trackplayer.c and
 * stream.c (included here, for their statics) and linked with its
 * decoder.c. The Ogg decoder is a stand-in that gives a clip the length
 * and rate it's told (libvorbisfile's, worked out by golden_uqm.py): the
 * cutting reads nothing else of a clip. The audio driver does nothing.
 *
 *     speech splice < COMMANDS
 *
 * runs the commands, a line each (texts and timestamps in hex, "-" for
 * none, "." for empty):
 *     L PATH LENGTH RATE     a clip that's there: its float length's bits
 *     B                      no tracks (StopTrack; no_page_break cleared)
 *     S PATH CB STAMPS TEXT  SpliceTrack (PATH "-": text appended)
 *     M N PATH... TEXT       SpliceMultiTrack
 *     E                      the chunks, a line each, then an empty one:
 * the start's and the length's float bits, chunk_end_time, tag_me,
 * track_num, whether it has a callback, is_null, start_sample, and the
 * text in hex ("-" for none).
 *
 *     speech scope SPEECH RATE CHANNELS SIZE WIDTH HEIGHT CALLS
 *
 * draws CALLS times from the speech or the music stream, each time over
 * samples made by sample () below, and writes each curve in hex.
 */

#include "libs/sound/trackplayer.c"
#include "libs/sound/stream.c"
#include <stdio.h>
#include <stdarg.h>

TFB_SoundSource soundSource[NUM_SOUNDSOURCES];
uio_DirHandle *contentDir;
int musicVolume;

void log_add (log_Level level, const char *fmt, ...) { }
uint32 GetTimeCounter (void) { return 1000; }
void LockMutex (Mutex m) { }
void UnlockMutex (Mutex m) { }
void StopSource (int source) { }
void SetMusicVolume (COUNT volume) { }
void audio_GenBuffers (uint32 n, audio_Object *pbufobj) { }
void audio_DeleteBuffers (uint32 n, audio_Object *pbufobj) { }

/* The formats scope uses: channels << 8 | bytes a sample. */
bool
audio_GetFormatInfo (uint32 format, int *channels, int *sample_size)
{
	*channels = format >> 8;
	*sample_size = format & 0xff;
	return true;
}

/* The clips that are there, and their decoder. */

static struct { char path[200]; float length; uint32 rate; } clips[4000];
static int num_clips;

static int
clip_of (const char *path)
{
	int i;
	for (i = 0; i < num_clips; ++i)
		if (strcmp (clips[i].path, path) == 0)
			return i;
	return -1;
}

int
fileExists2 (uio_DirHandle *dir, const char *path)
{
	return clip_of (path) >= 0;
}

typedef struct
{
	TFB_SoundDecoder decoder;
	int given;
	char room[256];	/* for decoder.c's Buffer decoder, which takes its place */
} CLIP_DECODER;

static const char *clip_GetName (void) { return "Ogg stand-in"; }
static bool clip_InitModule (int flags, const TFB_DecoderFormats *f) { return true; }
static void clip_TermModule (void) { }
static uint32 clip_GetStructSize (void) { return sizeof (CLIP_DECODER); }
static int clip_GetError (TFB_SoundDecoder *d) { return 0; }
static bool clip_Init (TFB_SoundDecoder *d) { return true; }
static void clip_Term (TFB_SoundDecoder *d) { }
static void clip_Close (TFB_SoundDecoder *d) { }
static uint32 clip_Seek (TFB_SoundDecoder *d, uint32 pos) { return pos; }
static uint32 clip_GetFrame (TFB_SoundDecoder *d) { return 0; }

static bool
clip_Open (TFB_SoundDecoder *d, uio_DirHandle *dir, const char *path)
{
	int i = clip_of (path);
	d->frequency = clips[i].rate;
	d->length = clips[i].length;
	d->is_null = false;
	d->need_swap = false;
	return true;
}

static int
clip_Decode (TFB_SoundDecoder *d, void *buf, sint32 size)
{
	CLIP_DECODER *clip = (CLIP_DECODER *) d;
	if (clip->given)
		return 0;
	clip->given = 1;
	memset (buf, 0, 16);
	return 16;
}

TFB_SoundDecoderFuncs ova_DecoderVtbl =
{
	clip_GetName, clip_InitModule, clip_TermModule, clip_GetStructSize, clip_GetError, clip_Init, clip_Term,
	clip_Open, clip_Close, clip_Decode, clip_Seek, clip_GetFrame,
};

static void
a_callback (CallbackArg arg)
{
}

static char *
unhex (const char *hex)
{
	static char text[4][20000];
	static int next;
	char *out = text[next = (next + 1) % 4];
	int i;
	unsigned byte;

	if (strcmp (hex, "-") == 0)
		return NULL;
	if (strcmp (hex, ".") == 0)
		hex = "";
	for (i = 0; hex[2 * i]; ++i)
	{
		sscanf (hex + 2 * i, "%2x", &byte);
		out[i] = byte;
	}
	out[i] = '\0';
	return out;
}

static unsigned
bits (float f)
{
	unsigned u;
	memcpy (&u, &f, sizeof u);
	return u;
}

static void
splice (void)
{
	static char line[60000];

	while (fgets (line, sizeof line, stdin))
	{
		char *what = strtok (line, " \n");

		if (*what == 'L')
		{
			unsigned length;
			strcpy (clips[num_clips].path, strtok (NULL, " \n"));
			length = strtoul (strtok (NULL, " \n"), NULL, 10);
			memcpy (&clips[num_clips].length, &length, sizeof length);
			clips[num_clips++].rate = strtoul (strtok (NULL, " \n"), NULL, 10);
		}
		else if (*what == 'B')
		{
			StopTrack ();
			no_page_break = 0;
		}
		else if (*what == 'S')
		{
			char *path = strtok (NULL, " \n");
			int cb = atoi (strtok (NULL, " \n"));
			char *stamps = unhex (strtok (NULL, " \n"));
			char *text = unhex (strtok (NULL, " \n"));
			SpliceTrack (strcmp (path, "-") == 0 ? NULL : path, text, stamps, cb ? a_callback : NULL);
		}
		else if (*what == 'M')
		{
			int n = atoi (strtok (NULL, " \n"));
			char *tracks[40];
			int i;
			for (i = 0; i < n; ++i)
				tracks[i] = strtok (NULL, " \n");
			tracks[n] = NULL;
			SpliceMultiTrack (tracks, unhex (strtok (NULL, " \n")));
		}
		else if (*what == 'E')
		{
			TFB_SoundChunk *c;
			for (c = chunks_head; c; c = c->next)
			{
				printf ("%u %u %d %d %u %d %d %u ", bits (c->start_time), bits (c->decoder->length), chunk_end_time (c),
						c->tag_me, c->track_num, c->callback != NULL, c->decoder->is_null, c->decoder->start_sample);
				if (c->text)
				{
					const unsigned char *t;
					for (t = (unsigned char *) c->text; *t; ++t)
						printf ("%02x", *t);
				}
				else
					printf ("-");
				printf ("\n");
			}
			printf ("\n");
		}
	}
}

/* A made-up sound: noise whose loudness changes from call to call (the
 * gain control's), with quiet calls among them (its pauses). */
static int
sample (int call, int frame, int channel)
{
	static const int loud[] = { 28000, 9000, 12000, 200, 3000, 32000, 60, 16000 };
	int amp = loud[(call / 24) % 8] / (1 + call % 3);
	return (int) ((unsigned) (frame * 7919 + channel * 104729 + call * 31 + 1) % (2 * amp + 1)) - amp;
}

static void
scope (int speech, uint32 rate, int channels, int size, int width, int height, int calls)
{
	TFB_SoundSource *source = &soundSource[speech ? SPEECH_SOURCE : MUSIC_SOURCE];
	static TFB_SoundSample playing;
	static TFB_SoundDecoder decoder;
	int frames = 8192, call, i, c;
	uint8 data[256];

	decoder.format = channels << 8 | size;
	decoder.frequency = rate;
	playing.decoder = &decoder;
	source->sample = &playing;
	source->stream_should_be_playing = TRUE;
	source->sbuf_size = frames * channels * size;
	source->sbuffer = malloc (source->sbuf_size);
	source->sbuf_lasttime = GetTimeCounter ();
	for (call = 0; call < calls; ++call)
	{
		for (i = 0; i < frames; ++i)
			for (c = 0; c < channels; ++c)
			{
				int s = sample (call, i, c);
				if (size == 2)
					((sint16 *) source->sbuffer)[i * channels + c] = s;
				else
					((uint8 *) source->sbuffer)[i * channels + c] = (s >> 8) + 128;
			}
		if (!GraphForegroundStream (data, width, height, speech))
			exit (1);
		for (i = 0; i < width; ++i)
			printf ("%02x", data[i]);
		printf ("\n");
	}
}

int
main (int argc, char *argv[])
{
	if (argc == 2 && strcmp (argv[1], "splice") == 0)
		splice ();
	else if (argc == 9 && strcmp (argv[1], "scope") == 0)
		scope (atoi (argv[2]), atoi (argv[3]), atoi (argv[4]), atoi (argv[5]), atoi (argv[6]), atoi (argv[7]),
				atoi (argv[8]));
	else
		return 2;
	return 0;
}
