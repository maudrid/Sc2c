/*
 * Attack on Crateris: record UQM's MOD music as UQM's own libmikmod plays
 * it, for the C# port's decoder (stage 6c item 2).
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 *
 * Built by tools/extract/golden_uqm.py and linked with UQM's bundled
 * libmikmod (src/libs/mikmod, every file its Makeinfo builds). It sets
 * libmikmod up as UQM's MikMod decoder does at the default (medium) sound
 * quality (decoders/modaud.c: moda_InitModule, moda_Open, its "Mem Buffer"
 * output driver and its uio reader, here over a plain file) and reads
 * the module as UQM's music streams do (decoder.c: SoundDecoder_Decode,
 * 4,096-byte buffers, looping by SoundDecoder_Rewind, which is moda_Seek;
 * stream.c: PlayStream rewinds before the first buffer).
 *
 *     music FILE FRAMES LOOPING
 *
 * writes the first FRAMES stereo frames (16-bit little-endian, left then
 * right) the stream gives, or fewer if it ends without LOOPING, to
 * standard output, and one JSON line to standard error:
 * {"loaded":1,"ends":[...],"restarts":[...],"eof":N or null}: the frames
 * at which a player tick found the song over (Player_Active false after
 * it), the frames at which the stream rewound it (looping), and the frames
 * written when the decoder gave no more (not looping).
 */

#include "libs/mikmod/mikmod_internals.h"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#define BUFFER_SIZE 4096	/* _GetMusicData's SoundDecoder_Load (..., 4096, ...) */

/* modaud.c's output driver: the mixer writes into the caller's buffer. */

static void *buffer;
static ULONG bufsize;
static ULONG written;

static ULONG *
mmout_SetOutputBuffer (void *buf, ULONG size)
{
	buffer = buf;
	bufsize = size;
	written = 0;
	return &written;
}

static BOOL
mmout_IsThere (void)
{
	return 1;
}

static BOOL
mmout_Init (void)
{
	md_mode |= DMODE_SOFT_MUSIC | DMODE_SOFT_SNDFX;
	return VC_Init ();
}

static void
mmout_Exit (void)
{
	VC_Exit ();
}

static void
mmout_Update (void)
{
	written = 0;
	if (!buffer || bufsize == 0)
		return;
	written = VC_WriteBytes (buffer, bufsize);
}

static BOOL
mmout_Reset (void)
{
	return 0;
}

static char drv_name[] = "Mem Buffer";
static char drv_version[] = "Mem Buffer driver v1.1";
static char drv_alias[] = "membuf";

static MDRIVER mmout_drv =
{
	NULL,
	drv_name,
	drv_version,
	0, 255,
	drv_alias,
#if (LIBMIKMOD_VERSION_MAJOR > 3) || \
		((LIBMIKMOD_VERSION_MAJOR == 3) && (LIBMIKMOD_VERSION_MINOR >= 2))
	NULL,
#endif
	NULL,
	mmout_IsThere,
	VC_SampleLoad,
	VC_SampleUnload,
	VC_SampleSpace,
	VC_SampleLength,
	mmout_Init,
	mmout_Exit,
	mmout_Reset,
	VC_SetNumVoices,
	VC_PlayStart,
	VC_PlayStop,
	mmout_Update,
	NULL,
	VC_VoiceSetVolume,
	VC_VoiceGetVolume,
	VC_VoiceSetFrequency,
	VC_VoiceGetFrequency,
	VC_VoiceSetPanning,
	VC_VoiceGetPanning,
	VC_VoicePlay,
	VC_VoiceStop,
	VC_VoiceStopped,
	VC_VoiceGetPosition,
	VC_VoiceRealVolume
};

/* modaud.c's reader, over stdio rather than uio (the same calls). */

typedef struct
{
	MREADER core;
	FILE *file;
} FILEREADER;

static BOOL
reader_Eof (MREADER *reader)
{
	return feof (((FILEREADER *) reader)->file);
}

static BOOL
reader_Read (MREADER *reader, void *ptr, size_t size)
{
	return fread (ptr, size, 1, ((FILEREADER *) reader)->file);
}

static int
reader_Get (MREADER *reader)
{
	return fgetc (((FILEREADER *) reader)->file);
}

static BOOL
reader_Seek (MREADER *reader, long offset, int whence)
{
	return fseek (((FILEREADER *) reader)->file, offset, whence);
}

static long
reader_Tell (MREADER *reader)
{
	return ftell (((FILEREADER *) reader)->file);
}

/* The player's ticks, counted to find where the song ends. */

static unsigned long long tick_frame;	/* the frame the next tick starts at */
static unsigned long long ends[64];
static int num_ends;

static void
counting_player (void)
{
	BOOL was = Player_Active ();
	Player_HandleTick ();
	if (was && !Player_Active () && num_ends < 64)
		ends[num_ends++] = tick_frame;
	/* VC1_WriteSamples' tickleft for this tick */
	tick_frame += (md_mixfreq * 125L) / (md_bpm * 50L);
}

/* modaud.c's moda_Decode and moda_Seek. */

static int
moda_Decode (MODULE *mod, void *buf, long size)
{
	ULONG *poutsize;

	Player_Start (mod);
	if (!Player_Active ())
		return 0;
	poutsize = mmout_SetOutputBuffer (buf, size);
	MikMod_Update ();
	return *poutsize;
}

static void
moda_Seek (MODULE *mod)
{
	Player_Start (mod);
	Player_SetPosition (0);
}

int
main (int argc, char *argv[])
{
	FILEREADER reader;
	FILE *fp;
	MODULE *mod;
	unsigned long long frames, done = 0;
	unsigned long long restarts[256];
	int num_restarts = 0;
	int looping, eof = 0, i;
	static unsigned char buf[BUFFER_SIZE];

	if (argc != 4)
	{
		fprintf (stderr, "usage: music FILE FRAMES LOOPING\n");
		return 2;
	}
	frames = strtoull (argv[2], NULL, 10);
	looping = atoi (argv[3]);

	/* moda_InitModule at audio_QUALITY_MEDIUM, UQM's default */
	MikMod_RegisterDriver (&mmout_drv);
	MikMod_RegisterAllLoaders ();
	md_mode = DMODE_SOFT_MUSIC | DMODE_STEREO | DMODE_16BITS | DMODE_INTERP;
	md_mixfreq = 44100;
	md_reverb = 0;
	md_pansep = 64;
	if (MikMod_Init (NULL))
	{
		fprintf (stderr, "MikMod_Init failed\n");
		return 1;
	}
	MikMod_RegisterPlayer (counting_player);

	/* moda_Open */
	fp = fopen (argv[1], "rb");
	if (!fp)
	{
		perror (argv[1]);
		return 1;
	}
	reader.core.Eof = reader_Eof;
	reader.core.Read = reader_Read;
	reader.core.Get = reader_Get;
	reader.core.Seek = reader_Seek;
	reader.core.Tell = reader_Tell;
	reader.file = fp;
	mod = Player_LoadGeneric ((MREADER *) &reader, 8, 0);
	fclose (fp);
	if (!mod)
	{
		fprintf (stderr, "{\"loaded\":0}\n");
		return 0;
	}
	mod->extspd = 1;
	mod->panflag = 1;
	mod->wrap = 0;
	mod->loop = 1;

	/* PlayStream (..., rewind) */
	moda_Seek (mod);

	/* SoundDecoder_Decode, buffer by buffer */
	while (done < frames && !eof)
	{
		long decoded = 0;
		long rc = 1;
		unsigned long long take;

		while (rc > 0 && decoded < BUFFER_SIZE)
		{
			rc = moda_Decode (mod, buf + decoded, BUFFER_SIZE - decoded);
			if (rc == 0)
			{
				if (looping)
				{
					if (num_restarts < 256)
						restarts[num_restarts++] = done + decoded / 4;
					moda_Seek (mod);
					rc = 1;
				}
			}
			else
				decoded += rc;
		}
		take = decoded / 4;
		if (take > frames - done)
			take = frames - done;
		fwrite (buf, 4, take, stdout);
		done += take;
		if (rc == 0)
			eof = 1;
	}

	fprintf (stderr, "{\"loaded\":1,\"ends\":[");
	for (i = 0; i < num_ends; ++i)
		fprintf (stderr, i ? ",%llu" : "%llu", ends[i]);
	fprintf (stderr, "],\"restarts\":[");
	for (i = 0; i < num_restarts; ++i)
		fprintf (stderr, i ? ",%llu" : "%llu", restarts[i]);
	if (eof)
		fprintf (stderr, "],\"eof\":%llu}\n", done);
	else
		fprintf (stderr, "],\"eof\":null}\n");
	Player_Free (mod);
	MikMod_Exit ();
	return 0;
}
