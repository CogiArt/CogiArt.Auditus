// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The panel /panel of the client shell: a window of its own, docked to the input bar, outside the page frame. It shows the
 * conversation with the action cards (the transcript component unchanged; inside the shell its turn is the mirror of the bar's) and
 * has no input. Its close command and Escape (outside an open dialog) hide the panel and tell the bar; the conversation stays in the
 * page for the next showing. It also hides when the bar asks for it, and takes over theme and
 * language changed in the text window. It asks for no start greeting and no setup guide.
 */
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame';
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, OnInit, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { AssistantPanelService } from '../../application/assistant/assistant-panel.service';
import { AssistantTurnService } from '../../application/assistant/assistant-turn.service';
import { SettingsFollowerService } from '../../application/shell/settings-follower.service';
import { AssistantTranscriptComponent } from '../surface/assistant-transcript/assistant-transcript.component';

const PANEL_PAGE_CLASS = 'auditus-panel-page';
const ESCAPE_KEY = 'Escape';

@Component({
  selector: 'app-panel',
  imports: [AssistantTranscriptComponent],
  template: '<app-assistant-transcript class="transcript-fill" />',
  styleUrl: './panel.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown)': 'onKeydown($event)' },
})
export class PanelComponent implements OnInit {
  private readonly turns = inject(AssistantTurnService);
  private readonly panel = inject(AssistantPanelService);
  private readonly modal = inject(NgbModal);
  private readonly settings = inject(SettingsFollowerService);
  private readonly destroyRef = inject(DestroyRef);
  /** Set in the chat window of a page of several apps: there closing the conversation closes the window. */
  private readonly chat = inject(KC_FRAME_OUTSIDE, { optional: true })?.chat;

  constructor() {
    const root = inject(DOCUMENT).documentElement;
    root.classList.add(PANEL_PAGE_CLASS);
    inject(DestroyRef).onDestroy(() => root.classList.remove(PANEL_PAGE_CLASS));
    this.open();
    effect(() => {
      if (!this.turns.overlayOpen()) untracked(() => this.hide());
    });
  }

  ngOnInit(): void {
    this.settings.start(false);
    this.panel.closeRequests.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.panel.close());
    this.turns.loadHistory();
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key !== ESCAPE_KEY || event.defaultPrevented || this.modal.hasOpenModals()) return;
    event.preventDefault();
    this.turns.closeOverlay();
  }

  private hide(): void {
    if (this.chat !== undefined) {
      this.chat.close();
      return;
    }
    this.panel.close();
    this.open();
  }

  private open(): void {
    if (!this.turns.overlayOpen()) this.turns.toggleOverlay();
  }
}
