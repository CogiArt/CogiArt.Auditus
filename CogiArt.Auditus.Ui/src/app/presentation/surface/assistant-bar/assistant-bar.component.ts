// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The input bar of the assistant, fixed at the bottom of the main area above the footer. Its row is the shared bar frame of CogiArt.Common
 * with the listen role (a turquoise stripe and an ear icon at its start): the frame draws the send icon (a paper plane; while a turn runs
 * it is replaced by stop, a square), the microphone with its level meter and the mark for a text the AI correction did not reach, the grip,
 * the fold command and the conversation toggle (the toggle of the transcript overlay), and
 * it takes Enter (send), Esc (inside the bar only: it cancels a recording, else hides the overlay and the greeting) and the hold-to-talk
 * of the field. The assistant fills the frame: the text field (the frame's field directive, so the frame knows where every character came
 * from), the microphone hint, the icon commands "Original einsetzen" and "stop the voice", the bubbles above the row and the overlay itself. When the speech recognition is ready the microphone icon
 * switches the talk mode on and off (and puts the focus in the field, so holding the space bar talks); while it is on, holding the space bar
 * records the question and letting go ends the recording. On a phone or tablet the icon records itself (a second click ends the recording).
 * The recognised text goes into the field behind what was typed, announced to the field directive as dictated, where the owner sends it.
 * When the server smoothed the dictation, "Original einsetzen" puts the text before the smoothing into the field instead, offered only
 * while the field still holds exactly what the recording put there and nothing was sent.
 * The microphone is the headless speech input of CogiArt.Common (SpeechInputController, provided by the bar itself); the controller keeps
 * how the AI correction of the last text went (resetCorrection after the text was sent), reads the state of the recognition when the bar
 * appears, when the window gets the focus and when the speech settings changed, and says when the local speech service does not answer
 * (the bar then shows the hint of the library with the model choice in the place of the microphone text). The bar can be moved: the grip of the
 * shared bar frame at its start is dragged with the mouse, a finger or a pen (the frame reports the pointer moves, so the text field and
 * the microphone never start a drag; the start of the press is read from its pointerdown, because the press must be
 * cancelled there anyway, so its start position is read there too) or moved with the arrow keys in the frame's step; Home returns it to its default place at once, and a double click does too (a double click that
 * ends two quick drags is not taken for a reset, the frame reports the two as separate requests). It always stays inside the main content area (never over the rail, header, navigation or footer), is clamped again when the
 * window changes, and its place is remembered on this device. Above (or below) the row sits the bubble of the start greeting, which the bar asks for once when it appears and which Esc, typing and asking close. The overlay itself is the transcript component, shown above the bar. The thread is read once when the bar
 * appears and forgotten when it goes away (sign-out), so a thread never stays in the memory of the page for the next owner.
 * An angle-right button next to the grip folds the bar to a round robot icon (so it covers little of a small screen); a click on the icon
 * unfolds the bar and puts the focus in the field (folding puts it on the icon). The folded state is remembered on this device and holds on every page. Folding is
 * refused while a recording or a question runs; it closes the overlay and the greeting, ends a spoken reply and drops a listening
 * microphone, so nothing runs while the bar is folded; a question that another page asks of the assistant unfolds the bar (without moving the focus), so its answer is never hidden. The folded icon keeps to the bottom end of the main area (it is not moved
 * with the grip; the chosen place of the full bar is kept for the next unfolding) and is clamped like the row.
 * Above the greeting sits the bubble of the channel setup guide. The bar creates the guide when it appears, also folded, so the guide
 * hears every navigate request of the assistant, and asks it once whether it may open itself at this start (the guide waits while the
 * settings page is open); a view of the guide or an error of it unfolds the bar, and every unfolding returns
 * the bar to its chosen place.
 * The bar takes the questions of the explain icons (AssistantExplainService): while it is there the icons are available and wait
 * while a turn runs; a click sends the fixed question of its topic like a typed one (it unfolds a folded bar). While the conversation
 * of an explain icon in an open dialog is open, the bar lies above that dialog, so the answer is seen without closing it; it goes back
 * below dialogs when the conversation closes, the dialog closes or another dialog opens (for example the confirmation of the bar's own
 * deletion of the history). Known limit: ng-bootstrap hides everything outside an open dialog from screen readers (aria-hidden)
 * and keeps the Tab key in the dialog, so the lifted answer is seen and scrolled with the mouse, not reached by a screen reader.
 * @param text - What the owner has typed or pasted so far (the field's text change, whatever its origin)
 * @param microphoneLocked - An answer runs and no recording does: the frame locks the microphone (a recording that an interruption started during an answer still ends with a click)
 * @param overlaySide - Whether the conversation overlay opens above the row or, near the top of the window, below it
 * @param originalOffer - The field as the last smoothed recording left it and the field with the text before the smoothing; null
 *   when there is nothing to offer
 * @param canCollapse - No recording and no question runs, so the bar may be folded
 */
import { afterNextRender, ChangeDetectionStrategy, Component, computed, DestroyRef, effect, ElementRef, inject, Injector, OnInit, signal, untracked, viewChild } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { KcBarComponent, KcBarDictation, KcBarFieldDirective, KcBarMove, KcBarOrigin, KcBarPointer, KcBarTextChange, KcBarTranscriptDirective } from '@cogiart/common/bar';
import { KcSpeechLocalUnreachableHintComponent, SpeechInputController, SpeechSettingsRevisionService } from '@cogiart/common/speech';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { map } from 'rxjs';
import { AssistantBarCollapseService } from '../../../application/assistant/assistant-bar-collapse.service';
import { AssistantBarPositionService } from '../../../application/assistant/assistant-bar-position.service';
import { AssistantExplainService } from '../../../application/assistant/assistant-explain.service';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { StartGreetingService } from '../../../application/assistant/start-greeting.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { ChannelSetupGuideService } from '../../../application/channel-setup/channel-setup-guide.service';
import { ASSISTANT_MESSAGE_MAX_CHARS } from '../../../domain/constants/assistant.constants';
import { AssistantBarPosition } from '../../../domain/constants/assistant-bar-position.constants';
import { EXPLAIN_TOPICS } from '../../../domain/constants/explain-topics.constants';
import { BAR_HOME, clampBarOffset, isBarHome, overlayPlacementOf, shiftBarRect } from '../../../domain/helpers/assistant-bar-position.helper';
import { appendTranscript } from '../../../domain/helpers/transcript-append.helper';
import { AssistantBarDrag } from '../../../domain/models/assistant/assistant-bar-drag.interface';
import { AssistantBarOffset } from '../../../domain/models/assistant/assistant-bar-offset.interface';
import { AssistantBarRect } from '../../../domain/models/assistant/assistant-bar-rect.interface';
import { AssistantOverlaySide } from '../../../domain/models/assistant/assistant-overlay-side.type';
import { OriginalTranscriptOffer } from '../../../domain/models/assistant/original-transcript-offer.interface';
import { ExplainTopic } from '../../../domain/models/assistant/explain-topic.type';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { AssistantGreetingBubbleComponent } from '../assistant-greeting/assistant-greeting-bubble.component';
import { AssistantTranscriptComponent } from '../assistant-transcript/assistant-transcript.component';
import { ChannelSetupBubbleComponent } from '../channel-setup/channel-setup-bubble.component';
import { ASSISTANT_BAR_ICONS } from './assistant-bar-icons.constants';
import { ASSISTANT_BAR_ROLE } from './assistant-bar-frame.constants';

@Component({
  selector: 'app-assistant-bar',
  imports: [
    TranslateModule,
    FaIconComponent,
    IconCommandDirective,
    KcBarComponent,
    KcBarFieldDirective,
    KcBarTranscriptDirective,
    KcSpeechLocalUnreachableHintComponent,
    AssistantTranscriptComponent,
    AssistantGreetingBubbleComponent,
    ChannelSetupBubbleComponent,
  ],
  providers: [SpeechInputController],
  templateUrl: './assistant-bar.component.html',
  styleUrl: './assistant-bar.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:resize)': 'refit()', '(window:focus)': 'mic.refresh()', '[class.bar-over-dialog]': 'overDialog()' },
})
export class AssistantBarComponent implements OnInit {
  protected readonly turns = inject(AssistantTurnService);
  protected readonly speech = inject(AssistantSpeechService);
  protected readonly mic = inject(SpeechInputController);
  private readonly greeting = inject(StartGreetingService);
  private readonly position = inject(AssistantBarPositionService);
  private readonly collapseState = inject(AssistantBarCollapseService);
  private readonly channelGuide = inject(ChannelSetupGuideService);
  private readonly explain = inject(AssistantExplainService);
  private readonly translate = inject(TranslateService);
  private readonly settingsRevision = inject(SpeechSettingsRevisionService).revision;
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly hostElement = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly field = viewChild(KcBarFieldDirective);
  private readonly frame = viewChild(KcBarComponent);
  private readonly bubble = viewChild<ElementRef<HTMLElement>>('bubble');
  private applied: AssistantBarOffset = BAR_HOME;
  private drag: AssistantBarDrag | null = null;
  private dragMoved = false;
  private pressPending = false;
  private dragEndedAt: number | null = null;

  protected readonly icons = ASSISTANT_BAR_ICONS;
  protected readonly barRole = ASSISTANT_BAR_ROLE;
  protected readonly maxChars = ASSISTANT_MESSAGE_MAX_CHARS;
  protected readonly text = signal('');
  private readonly originalOffer = signal<OriginalTranscriptOffer | null>(null);
  protected readonly canInsertOriginal = computed(() => !this.turns.running() && this.originalOffer()?.shown === this.text());
  protected readonly overlaySide = signal<AssistantOverlaySide>('above');
  protected readonly canSend = computed(() => !this.turns.running() && this.text().trim() !== '');
  protected readonly collapsed = this.collapseState.collapsed;
  protected readonly canCollapse = computed(() => !this.turns.running() && this.mic.phase() === 'idle');
  protected readonly microphoneLocked = computed(() => this.turns.running() && this.mic.phase() !== 'recording');
  private readonly dialogCount = toSignal(this.modal.activeInstances.pipe(map((dialogs) => dialogs.length)), { initialValue: 0 });
  private readonly explainedInDialogs = signal<number | null>(null);
  protected readonly overDialog = computed(
    () => this.turns.overlayOpen() && this.explainedInDialogs() === this.dialogCount(),
  );

  constructor() {
    afterNextRender(() => this.refit());
    this.explain.attach(this.turns.running);
    inject(DestroyRef).onDestroy(() => {
      this.explain.detach(this.turns.running);
      this.turns.reset();
      this.greeting.reset();
      this.speech.stop();
      this.mic.cancel();
    });
    effect(() => {
      this.settingsRevision();
      untracked(() => this.mic.refresh());
    });
    effect(() => {
      if (this.collapsed() && (this.turns.running() || this.turns.overlayOpen())) untracked(() => this.reveal(false));
    });
    effect(() => {
      if (!this.overDialog() && this.explainedInDialogs() !== null) untracked(() => this.explainedInDialogs.set(null));
    });
    effect(() => {
      if (!this.collapsed()) untracked(() => afterNextRender(() => this.refit(), { injector: this.injector }));
    });
    this.explain.questions.pipe(takeUntilDestroyed()).subscribe((topic) => this.askExplanation(topic));
  }

  ngOnInit(): void {
    this.turns.loadHistory();
    this.speech.refresh();
    this.channelGuide.offerAtStart();
    if (!this.collapsed()) this.greeting.start();
  }

  protected refit(): void {
    this.place(this.collapsed() ? BAR_HOME : this.position.offset());
  }

  protected fold(): void {
    if (!this.canCollapse()) return;
    this.greeting.dismiss();
    this.turns.closeOverlay();
    this.speech.stop();
    this.mic.cancel();
    this.collapseState.collapse();
    afterNextRender(
      () => {
        this.refit();
        this.bubble()?.nativeElement.focus();
      },
      { injector: this.injector },
    );
  }

  protected unfold(): void {
    this.reveal(true);
  }

  protected onMoveStarted(): void {
    this.pressPending = true;
    this.dragEndedAt = null;
  }

  protected onFramePointerDown(event: PointerEvent): void {
    if (!this.pressPending) return;
    this.pressPending = false;
    event.preventDefault();
    this.drag = { pointerId: event.pointerId, startX: event.clientX, startY: event.clientY, origin: this.applied };
    this.dragMoved = false;
  }

  protected onPointerMoved(pointer: KcBarPointer): void {
    const drag = this.drag;
    if (drag === null || pointer.pointerId !== drag.pointerId) return;
    if (pointer.clientX !== drag.startX || pointer.clientY !== drag.startY) this.dragMoved = true;
    this.position.moveTo(this.place({ x: drag.origin.x + pointer.clientX - drag.startX, y: drag.origin.y + pointer.clientY - drag.startY }));
  }

  protected onPointerEnded(): void {
    if (this.drag === null) return;
    this.dragEndedAt = this.dragMoved ? performance.now() : null;
    this.drag = null;
    this.position.commit();
  }

  protected onMovedBy(move: KcBarMove): void {
    this.position.moveTo(this.place({ x: this.applied.x + move.dx, y: this.applied.y + move.dy }));
    this.position.commit();
  }

  protected onMoveHome(): void {
    this.dragEndedAt = null;
    this.resetPosition();
  }

  protected onMoveReset(): void {
    const afterDrag = this.dragEndedAt !== null && performance.now() - this.dragEndedAt < AssistantBarPosition.DOUBLE_CLICK_GUARD_MS;
    this.dragEndedAt = null;
    if (afterDrag) return;
    this.resetPosition();
  }

  protected resetPosition(): void {
    this.position.reset();
    this.place(BAR_HOME);
  }

  protected onTextChange(change: KcBarTextChange): void {
    this.greeting.dismiss();
    this.text.set(change.text);
    this.mic.clearMessage();
  }

  protected onEscape(): void {
    this.greeting.dismiss();
    this.turns.closeOverlay();
  }

  protected onMicrophonePressed(): void {
    if (this.mic.talkModeOffered) this.focusField();
  }

  protected onDictated(dictation: KcBarDictation): void {
    const current = this.text();
    const shown = appendTranscript(current, dictation.text, this.maxChars);
    this.field()?.adopt(shown, dictation.origin);
    this.text.set(shown);
    this.originalOffer.set(
      dictation.beforeCleanup === null ? null : { shown, original: appendTranscript(current, dictation.beforeCleanup, this.maxChars) },
    );
    this.focusFieldAfterRender();
  }

  protected insertOriginal(): void {
    const offer = this.originalOffer();
    if (offer === null || !this.canInsertOriginal()) return;
    this.field()?.adopt(offer.original, KcBarOrigin.DICTATED);
    this.text.set(offer.original);
    this.originalOffer.set(null);
    this.focusFieldAfterRender();
  }

  protected send(): void {
    if (!this.canSend()) return;
    const question = this.text();
    this.text.set('');
    this.originalOffer.set(null);
    this.mic.resetCorrection();
    this.greeting.dismiss();
    this.speech.prepare();
    void this.turns.send(question);
    this.focusField();
  }

  private askExplanation(topic: ExplainTopic): void {
    const question = this.translate.instant(EXPLAIN_TOPICS[topic].questionKey) as string;
    const dialogs = this.dialogCount();
    this.explainedInDialogs.set(dialogs > 0 ? dialogs : null);
    this.greeting.dismiss();
    this.speech.prepare();
    void this.turns.send(question);
  }

  protected focusField(): void {
    this.field()?.focus();
  }

  private focusFieldAfterRender(): void {
    afterNextRender(() => this.focusField(), { injector: this.injector });
  }

  protected stopSpeaking(): void {
    this.speech.stop();
    this.focusField();
  }

  protected stop(): void {
    this.turns.stop();
    this.focusField();
  }

  private reveal(focus: boolean): void {
    this.collapseState.expand();
    afterNextRender(
      () => {
        this.refit();
        if (focus) this.focusField();
      },
      { injector: this.injector },
    );
  }

  private bounds(): AssistantBarRect {
    const area = this.hostElement.ownerDocument.getElementById(AssistantBarPosition.BOUNDS_ELEMENT_ID);
    const rect = area === null ? null : area.getBoundingClientRect();
    return rect === null
      ? { left: 0, top: 0, right: globalThis.innerWidth, bottom: globalThis.innerHeight }
      : { left: rect.left, top: rect.top, right: rect.right, bottom: rect.bottom };
  }

  private place(desired: AssistantBarOffset): AssistantBarOffset {
    const target = this.frame()?.rowElement() ?? this.bubble()?.nativeElement;
    if (target === undefined) return this.applied;
    const bounds = this.bounds();
    const base = shiftBarRect(target.getBoundingClientRect(), { x: -this.applied.x, y: -this.applied.y });
    const next = clampBarOffset(desired, base, bounds);
    this.applied = next;
    this.hostElement.style.transform = isBarHome(next) ? '' : `translate(${next.x}px, ${next.y}px)`;
    const placement = overlayPlacementOf(shiftBarRect(base, next), bounds);
    this.overlaySide.set(placement.side);
    this.hostElement.style.setProperty(AssistantBarPosition.OVERLAY_SPACE_VARIABLE, `${Math.round(placement.space)}px`);
    return next;
  }
}
