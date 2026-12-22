// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Gives a window its AssistantTurnService: inside the client shell every window but the input bar shows the bar's turn through the
 * mirror; the bar and a plain browser run turns themselves.
 */
import { inject } from '@angular/core';
import { ShellWindowService } from '../shell/shell-window.service';
import { AssistantTurnMirrorService } from './assistant-turn-mirror.service';
import { AssistantTurnService } from './assistant-turn.service';

export const assistantTurnServiceFactory = (): AssistantTurnService =>
  inject(ShellWindowService).usesMirror ? inject(AssistantTurnMirrorService) : new AssistantTurnService();
