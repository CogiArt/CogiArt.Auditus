// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The assistant turn as the panel and the text window see it inside the client shell: the same surface as AssistantTurnService,
 * filled from what the input bar publishes. It calls no server and runs no turn: stop, confirm, cancel, undo, delete history and
 * the fixed help questions become commands to the bar, sent only while this window is visible. Its answerEvents, navigations and
 * guideOpenings never emit (the bar speaks the answer and follows the assistant's requests). Showing and hiding the conversation
 * stays local to this window. A sign-out empties it.
 */
import { DOCUMENT } from '@angular/common';
import { effect, inject, Injectable, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AssistantBridgeCommandName, AssistantBridgeMessageType } from '../../domain/constants/assistant-bridge.constants';
import { AssistantMessage } from '../../domain/models/assistant/assistant-message.interface';
import { AssistantBridgeCommand } from '../../domain/models/assistant-bridge/assistant-bridge-command.type';
import { AssistantBridgeMessage } from '../../domain/models/assistant-bridge/assistant-bridge-message.type';
import { AssistantBridgeState } from '../../domain/models/assistant-bridge/assistant-bridge-state.interface';
import { AssistantBridgeChannel } from '../../infrastructure/broadcast/assistant-bridge.channel';
import { SessionService } from '../session/session.service';
import { AssistantTurnService } from './assistant-turn.service';

@Injectable({ providedIn: 'root' })
export class AssistantTurnMirrorService extends AssistantTurnService {
  private readonly channel = inject(AssistantBridgeChannel);
  private readonly view = inject(DOCUMENT);

  constructor() {
    super();
    this.barAvailable.set(false);
    const session = inject(SessionService);
    this.channel.connect();
    this.channel.messages.pipe(takeUntilDestroyed()).subscribe((message) => this.receive(message));
    this.loadHistory();
    effect(() => {
      if (session.state() === 'SignedOut') untracked(() => this.reset());
    });
  }

  override send(): Promise<boolean> {
    return Promise.resolve(false);
  }

  override askSetupHelp(): Promise<boolean> {
    return this.ask({ command: AssistantBridgeCommandName.SETUP_HELP });
  }

  override askNotificationHelp(): Promise<boolean> {
    return this.ask({ command: AssistantBridgeCommandName.NOTIFICATION_HELP });
  }

  override stop(): void {
    this.command({ command: AssistantBridgeCommandName.STOP });
  }

  override loadHistory(): void {
    this.channel.post({ type: AssistantBridgeMessageType.HELLO });
  }

  override clearHistory(): void {
    if (this.running() || this.clearing()) return;
    this.command({ command: AssistantBridgeCommandName.CLEAR });
  }

  override confirmCard(key: string): void {
    const pendingId = this.waitingPendingId(key);
    if (pendingId === null || this.actionBusy() || this.running()) return;
    this.command({ command: AssistantBridgeCommandName.CONFIRM, key, pendingId });
  }

  override cancelCard(key: string): void {
    const pendingId = this.waitingPendingId(key);
    if (pendingId === null || this.actionBusy()) return;
    this.command({ command: AssistantBridgeCommandName.CANCEL, key, pendingId });
  }

  override undoCard(key: string): void {
    const card = this.messages().find((line) => line.key === key)?.action;
    if (card === undefined || !card.canUndo || card.logId === null || this.actionBusy() || this.running()) return;
    this.command({ command: AssistantBridgeCommandName.UNDO, key, logId: card.logId });
  }

  override reset(): void {
    this.messages.set([]);
    this.running.set(false);
    this.currentSkill.set(null);
    this.errorCode.set(null);
    this.clearing.set(false);
    this.actionBusy.set(false);
    this.speechFailureKey.set(null);
  }

  private ask(command: AssistantBridgeCommand): Promise<boolean> {
    if (this.running() || !this.barAvailable()) return Promise.resolve(false);
    return Promise.resolve(this.command(command));
  }

  private waitingPendingId(key: string): string | null {
    const card = this.messages().find((line) => line.key === key)?.action;
    return card?.state === 'pending' ? card.pendingId : null;
  }

  private command(command: AssistantBridgeCommand): boolean {
    if (this.view.visibilityState === 'hidden') return false;
    this.channel.post({ type: AssistantBridgeMessageType.COMMAND, ...command });
    return true;
  }

  private receive(message: AssistantBridgeMessage): void {
    if (message.type === AssistantBridgeMessageType.STATE) this.follow(message.state);
    if (message.type === AssistantBridgeMessageType.LINES) this.merge(message.lines, message.replace);
  }

  private follow(state: AssistantBridgeState): void {
    this.barAvailable.set(state.barVisible);
    this.speechFailureKey.set(state.speechFailureKey);
    this.running.set(state.running);
    this.currentSkill.set(state.currentSkill);
    this.errorCode.set(state.errorCode);
    this.clearing.set(state.clearing);
    this.actionBusy.set(state.actionBusy);
  }

  private merge(lines: readonly AssistantMessage[], replace: boolean): void {
    if (replace) {
      this.messages.set(lines);
      return;
    }
    const byKey = new Map(lines.map((line) => [line.key, line]));
    this.messages.update((old) => {
      const known = new Set(old.map((line) => line.key));
      return [...old.map((line) => byKey.get(line.key) ?? line), ...lines.filter((line) => !known.has(line.key))];
    });
  }
}
