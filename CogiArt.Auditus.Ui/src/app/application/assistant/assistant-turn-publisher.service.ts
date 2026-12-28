// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The bar's side of the bridge between the windows inside the client shell: it sends the state and the lines of the turn (all of
 * them when it starts and when a window says hello, then only what changed) and carries out the commands of the mirrors. A card
 * command acts only on the line with that key whose card still waits (or can still be undone) with exactly the id the command
 * names, so a mirror can never approve a card other than the one the owner saw. A fixed question (setup help, notification help) is refused while the bar
 * window is hidden, signed out or busy. It works in a shell window and in the window of a page of several apps that draws the
 * input bar, for that page's chat window; elsewhere it does nothing.
 * @param windowShown - The chat window of a page of several apps shows the conversation
 * @param panelClosed - The panel was closed (its button or Escape there)
 */
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame';
import { DOCUMENT } from '@angular/common';
import { DestroyRef, effect, inject, Injectable, Injector, Signal, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable, Subject } from 'rxjs';
import { AssistantBridgeCommandName, AssistantBridgeMessageType } from '../../domain/constants/assistant-bridge.constants';
import { AssistantActionCard } from '../../domain/models/assistant/assistant-action-card.interface';
import { AssistantMessage } from '../../domain/models/assistant/assistant-message.interface';
import { AssistantBridgeCommand } from '../../domain/models/assistant-bridge/assistant-bridge-command.type';
import { AssistantBridgeMessage } from '../../domain/models/assistant-bridge/assistant-bridge-message.type';
import { AssistantBridgeState } from '../../domain/models/assistant-bridge/assistant-bridge-state.interface';
import { AssistantBridgeChannel } from '../../infrastructure/broadcast/assistant-bridge.channel';
import { SessionService } from '../session/session.service';
import { ShellWindowService } from '../shell/shell-window.service';
import { AssistantSpeechService } from './assistant-speech.service';
import { AssistantTurnService } from './assistant-turn.service';

@Injectable({ providedIn: 'root' })
export class AssistantTurnPublisherService {
  private readonly channel = inject(AssistantBridgeChannel);
  private readonly turns = inject(AssistantTurnService);
  private readonly speech = inject(AssistantSpeechService);
  private readonly session = inject(SessionService);
  private readonly shellWindow = inject(ShellWindowService);
  private readonly barOutside = inject(KC_FRAME_OUTSIDE, { optional: true })?.bar !== undefined;
  private readonly document = inject(DOCUMENT);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private readonly visible = signal(true);
  private readonly closed = new Subject<void>();
  private readonly inWindow = signal(false);
  private published: readonly AssistantMessage[] | null = null;
  private started = false;

  readonly windowShown: Signal<boolean> = this.inWindow.asReadonly();
  readonly panelClosed: Observable<void> = this.closed.asObservable();

  start(): void {
    if (this.started || !(this.shellWindow.hosted || this.barOutside)) return;
    this.started = true;
    const follow = (): void => this.visible.set(this.document.visibilityState !== 'hidden');
    follow();
    this.document.addEventListener('visibilitychange', follow);
    this.destroyRef.onDestroy(() => this.document.removeEventListener('visibilitychange', follow));
    this.channel.connect();
    this.channel.messages.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((message) => this.receive(message));
    effect(
      () => {
        const state = this.stateNow();
        untracked(() => this.channel.post({ type: AssistantBridgeMessageType.STATE, state }));
      },
      { injector: this.injector },
    );
    effect(
      () => {
        const lines = this.turns.messages();
        untracked(() => this.publishChanges(lines));
      },
      { injector: this.injector },
    );
  }

  private stateNow(): AssistantBridgeState {
    return {
      running: this.turns.running(),
      currentSkill: this.turns.currentSkill(),
      errorCode: this.turns.errorCode(),
      clearing: this.turns.clearing(),
      actionBusy: this.turns.actionBusy(),
      barVisible: this.visible(),
      speechFailureKey: this.speech.failureKey(),
    };
  }

  private publishChanges(lines: readonly AssistantMessage[]): void {
    const before = this.published;
    this.published = lines;
    const appendOnly = before !== null && before.every((line, index) => lines[index]?.key === line.key);
    if (!appendOnly) {
      this.publishLines(lines, true);
      return;
    }
    const changed = lines.filter((line, index) => before[index] !== line);
    if (changed.length > 0) this.publishLines(changed, false);
  }

  private publishLines(lines: readonly AssistantMessage[], replace: boolean): void {
    this.channel.post({ type: AssistantBridgeMessageType.LINES, lines, replace });
  }

  private receive(message: AssistantBridgeMessage): void {
    switch (message.type) {
      case AssistantBridgeMessageType.HELLO:
        this.channel.post({ type: AssistantBridgeMessageType.STATE, state: this.stateNow() });
        this.publishLines(this.turns.messages(), true);
        break;
      case AssistantBridgeMessageType.COMMAND:
        this.execute(message);
        break;
      case AssistantBridgeMessageType.PANEL_SHOWN:
        this.inWindow.set(true);
        break;
      case AssistantBridgeMessageType.PANEL_CLOSED:
        this.inWindow.set(false);
        this.closed.next();
        break;
    }
  }

  private execute(command: AssistantBridgeCommand): void {
    switch (command.command) {
      case AssistantBridgeCommandName.STOP:
        this.turns.stop();
        break;
      case AssistantBridgeCommandName.CLEAR:
        this.turns.clearHistory();
        break;
      case AssistantBridgeCommandName.SETUP_HELP:
        this.ask(() => this.turns.askSetupHelp());
        break;
      case AssistantBridgeCommandName.NOTIFICATION_HELP:
        this.ask(() => this.turns.askNotificationHelp());
        break;
      case AssistantBridgeCommandName.CONFIRM:
        if (this.waitingCard(command.key, command.pendingId) !== null) this.turns.confirmCard(command.key);
        break;
      case AssistantBridgeCommandName.CANCEL:
        if (this.waitingCard(command.key, command.pendingId) !== null) this.turns.cancelCard(command.key);
        break;
      case AssistantBridgeCommandName.UNDO:
        if (this.cardOf(command.key)?.logId === command.logId) this.turns.undoCard(command.key);
        break;
    }
  }

  private ask(question: () => Promise<boolean>): void {
    if (this.document.visibilityState === 'hidden' || this.session.state() !== 'SignedIn' || this.turns.running()) return;
    this.speech.prepare();
    void question();
  }

  private cardOf(key: string): AssistantActionCard | null {
    return this.turns.messages().find((line) => line.key === key)?.action ?? null;
  }

  private waitingCard(key: string, pendingId: string): AssistantActionCard | null {
    const card = this.cardOf(key);
    return card?.state === 'pending' && card.pendingId === pendingId ? card : null;
  }
}
