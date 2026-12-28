// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The panel /panel of the client shell: a window of its own, docked to the input bar, outside the page frame. It shows the
 * conversation with the action cards (the transcript component; inside the shell its turn is the mirror of the bar's) and
 * has no input. Its close command and Escape (outside an open dialog) hide the panel and tell the bar; the conversation stays in the
 * page for the next showing. In the chat window of a page of several apps they close that window instead, and the bar hears
 * whether the conversation is shown there, so that it does not show a second one. Escape inside the panel is
 * the panel's own and closes once; while the page shows something else in its place (the list of all conversations) Escape is not
 * meant for it. It also hides when the bar asks for it, and takes over theme and
 * language changed in the text window. It asks for no start greeting and no setup guide.
 */
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame';
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, inject, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { AssistantPanelService } from '../../application/assistant/assistant-panel.service';
import { AssistantTurnService } from '../../application/assistant/assistant-turn.service';
import { SettingsFollowerService } from '../../application/shell/settings-follower.service';
import { AssistantTranscriptComponent } from '../surface/assistant-transcript/assistant-transcript.component';

const PANEL_PAGE_CLASS = 'auditus-panel-page';
const ESCAPE_KEY = 'Escape';
const HIDDEN_SELECTOR = '[hidden]';
const PANEL_FRAME_SELECTOR = 'kc-panel-frame';

@Component({
  selector: 'app-panel',
  imports: [AssistantTranscriptComponent],
  template: '<app-assistant-transcript [fill]="true" (closed)="close()" />',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown)': 'onKeydown($event)', '(window:pagehide)': 'leave()' },
})
export class PanelComponent implements OnInit {
  private readonly turns = inject(AssistantTurnService);
  private readonly panel = inject(AssistantPanelService);
  private readonly modal = inject(NgbModal);
  private readonly settings = inject(SettingsFollowerService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  /** Set in the chat window of a page of several apps: there closing the conversation closes the window. */
  private readonly chat = inject(KC_FRAME_OUTSIDE, { optional: true })?.chat;

  constructor() {
    const root = inject(DOCUMENT).documentElement;
    root.classList.add(PANEL_PAGE_CLASS);
    inject(DestroyRef).onDestroy(() => root.classList.remove(PANEL_PAGE_CLASS));
  }

  ngOnInit(): void {
    this.settings.start(false);
    this.panel.closeRequests.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.panel.close());
    this.turns.loadHistory();
    if (this.chat === undefined) return;
    const announced = this.panel.announceWindow();
    this.destroyRef.onDestroy(() => {
      announced.unsubscribe();
      this.leave();
    });
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key !== ESCAPE_KEY || event.repeat || event.defaultPrevented || this.modal.hasOpenModals()) return;
    if (this.host.closest(HIDDEN_SELECTOR) !== null) return;
    event.preventDefault();
    if (event.target instanceof Node && this.host.querySelector(PANEL_FRAME_SELECTOR)?.contains(event.target)) return;
    this.close();
  }

  protected close(): void {
    if (this.chat === undefined) {
      this.panel.close();
      return;
    }
    this.leave();
    this.chat.close();
  }

  protected leave(): void {
    if (this.chat !== undefined) this.panel.windowGone();
  }
}
