/*
 * Attack on Crateris: do-nothing stand-ins for the parts of UQM that
 * battle.c links but doesn't need to run a battle: drawing (the screen,
 * the status panel, the transition), sound and music (but what battle.c
 * records of them: UQM's sounds.c is linked, and battle.c records what it
 * plays, and the victory ditties), the clock's waiting, string tables,
 * and the game's other screens and ship queues.
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 *
 * The draw build (-DRECORD_DRAW) records the drawing instead
 * (battle.c), without the stand-ins it replaces.
 *
 * Compiled without UQM's headers, so each stand-in can take any
 * arguments; functions return 0 and the data are zeroed space. None of
 * them is reached in a battle but to draw, to play or stop a sound or
 * music or to wait, but for PLRPlaying: with no music playing,
 * readyForBattleEnd (tactrans.c) is ready at once, so new_ship never
 * waits for a victory ditty (a dead ship's element goes after the frames
 * cleanup_dead_ship gives it).
 */

long Async_process () { return 0; }
long BatchGraphics () { return 0; }
#ifndef RECORD_MELEE
long Build () { return 0; }
#endif
long ClearDrawable () { return 0; }
#ifndef RECORD_MELEE
long CloneShipFragment () { return 0; }
#endif
long CreateContextAux () { return 0; }
long CurrentInputToBattleInput () { return 0; }
long DestroyContext () { return 0; }
long DestroyDrawable () { return 0; }
long DestroyMusic () { return 0; }
long DestroyStringTable () { return 0; }
#ifndef RECORD_DRAW
long DrawBatch () { return 0; }
#endif
#ifndef RECORD_DRAW
long DrawFilledRectangle () { return 0; }
#endif
#ifndef RECORD_DRAW
long DrawFilledStamp () { return 0; }
#endif
#ifndef RECORD_DRAW
long DrawRectangle () { return 0; }
#endif
#ifndef RECORD_DRAW
long DrawStamp () { return 0; }
#endif
#ifndef RECORD_MELEE
long FindMasterShip () { return 0; }
#endif
#ifndef RECORD_DRAW
long font_DrawText () { return 0; }
#endif
#ifndef RECORD_MELEE
long free_gravity_well () { return 0; }
#endif
long FreeHyperspace () { return 0; }
#ifndef RECORD_DRAW
long GetContextClipRect () { return 0; }
#endif
#ifndef RECORD_MELEE
long GetInitialMeleeStarShips () { return 0; }
#endif
#ifndef RECORD_DRAW
long GetStringAddress () { return 0; }
#endif
#ifndef RECORD_DRAW
long GetStringLength () { return 0; }
#endif
long hyper_transition () { return 0; }
long InitGroupInfo () { return 0; }
long InitPlanetInfo () { return 0; }
long InitSISContexts () { return 0; }
long LoadHyperspace () { return 0; }
long LoadMusicInstance () { return 0; }
long log_add () { return 0; }
#ifndef RECORD_MELEE
long MeleeGameOver () { return 0; }
#endif
#ifndef RECORD_MELEE
long MeleeShipDeath () { return 0; }
#endif
long MoveSIS () { return 0; }
long PLRPlaying () { return 0; }
long ReleaseStringTable () { return 0; }
long ScreenTransition () { return 0; }
#ifndef RECORD_DRAW
long SetContext () { return 0; }
#endif
long SetContextBackGroundColor () { return 0; }
#ifndef RECORD_DRAW
long SetContextClipRect () { return 0; }
#endif
long SetContextFGFrame () { return 0; }
#ifndef RECORD_DRAW
long SetContextFont () { return 0; }
#endif
#ifndef RECORD_DRAW
long SetContextForeGroundColor () { return 0; }
#endif
long SetContextOrigin () { return 0; }
#ifndef RECORD_DRAW
long SetGraphicScale () { return 0; }
#endif
long SetGraphicScaleMode () { return 0; }
long SetMenuSounds () { return 0; }
#ifndef RECORD_MELEE
long SetRaceAllied () { return 0; }
#endif
long SetTransitionSource () { return 0; }
long SleepThreadUntil () { return 0; }
long StopMusic () { return 0; }
long TaskSwitch () { return 0; }
long TFB_DrawScreen_SetMipmap () { return 0; }
long UnbatchGraphics () { return 0; }
long UninitGroupInfo () { return 0; }
long UninitPlanetInfo () { return 0; }
long utf8StringCopy () { return 0; }

char CurStarDescPtr[64], FlagStatFrame[64], FontGradFrame[64],
		GameStrings[64], MiscDataFrame[64];
#ifndef RECORD_MELEE
char master_q[256];
#endif
#ifndef RECORD_DRAW
char StatusFrame[64];   /* the draw build has its own (battle.c) */
#endif

#ifdef RECORD_MELEE
/* The melee build's too: the pick's flashing, the fades between screens and
 * the wait for the menu's sounds (battle_melee.c has the clock, the keys and
 * the drawing's contexts). */
long ClearPlayerInputAll () { return 0; }
long FadeMusic () { return 0; }
long FadeScreen () { return 0; }
long Flash_createHighlight () { return 0; }
long Flash_process () { return 0; }
long Flash_setFrameTime () { return 0; }
long Flash_setMergeFactors () { return 0; }
long Flash_setRect () { return 0; }
long Flash_setSpeed () { return 0; }
long Flash_start () { return 0; }
long Flash_terminate () { return 0; }
long FlushColorXForms () { return 0; }
long SetDefaultMenuRepeatDelay () { return 0; }
long WaitForSoundEnd () { return 0; }
#endif
