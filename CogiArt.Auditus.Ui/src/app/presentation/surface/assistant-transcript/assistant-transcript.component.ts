// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The thread with the assistant in the shared panel of CogiArt.Common (kc-panel-frame: card, head with the ear and the name of Auditus,
 * scroll area that follows the newest line unless the owner scrolled up), each line drawn by the shared kc-chat-line: the lines of the
 * assistant on the start side beside the ear of Auditus, the lines of the owner on the end side beside a person in the role colour, an answer with
 * its simple Markdown formatting built from text nodes (KcMarkdownComponent: bold, italic, code, lists, paragraphs; never HTML,
 * never a link) and a line of the owner as escaped plain text, each with its date and time in the UI language (the role is kept
 * as hidden text for screen readers; the round icons of a line sit below its bubble, and an action card stands without a bubble). It also shows a hint while the assistant
 * answers (with the skill it uses), a small info icon with a tooltip on an answer that holds a number although no skill ran in
 * its turn, the text of the last failure by its code, the text of a failed spoken reply, the panel's bin that deletes the whole thread
 * (after a confirmation), the start
 * greeting as the first line when there is one (outside the thread: it is not stored and not counted), an action card for each
 * proposed or executed action of this session, and the panel's cross. A page of several apps may draw card and head itself; the
 * panel then only fills its place and does what is asked there. Below the bubble of each finished answer sits a
 * round speaker icon that reads it aloud (only while the voice is ready and spoken replies are on, and not while a turn runs, so
 * an answer that is still coming has none). It is not a chat window and takes no input; the
 * bar below it does.
 * @param fill - The panel takes the whole window instead of the room beside the bar
 * @param closed - The cross was used, or Escape was pressed inside the panel; the place that shows the panel hides it
 * @param turns - The state of the assistant
 */
import { ChangeDetectionStrategy, Component, computed, inject, Injector, input, output } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbModal, NgbTooltip } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { AssistantRetentionService } from '../../../application/assistant/assistant-retention.service';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { StartGreetingService } from '../../../application/assistant/start-greeting.service';
import { KcBarRole, KcChatLineComponent, KcPanelFrameComponent } from '@cogiart/common/bar';
import { LanguageService } from '@cogiart/common/language';
import { KcMarkdownComponent } from '@cogiart/common/markdown';
import { ASSISTANT_ERROR_KEYS, ASSISTANT_SKILL_FALLBACK_KEY, ASSISTANT_SKILL_KEYS } from '../../../domain/constants/assistant.constants';
import { AssistantMessage } from '../../../domain/models/assistant/assistant-message.interface';
import { AssistantRole } from '../../../domain/models/assistant/assistant-role.type';
import { CONFIRM_DIALOG_TITLE_ID } from '../../shared/confirm-dialog/confirm-dialog-title.constants';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { openGuardedDialog } from '../../shared/dialog/open-guarded-dialog.helper';
import { TimestampPipe } from '../../shared/pipes/timestamp.pipe';
import { AssistantActionCardComponent } from '../assistant-action-card/assistant-action-card.component';
import { AssistantGreetingSpeakComponent } from '../assistant-greeting/assistant-greeting-speak.component';
import { AssistantMessageSpeakComponent } from './assistant-message-speak.component';
import { ASSISTANT_TRANSCRIPT_ICONS } from './assistant-transcript-icons.constants';

const CLEAR_TITLE_KEY = 'assistant.clear.title';
const CLEAR_MESSAGE_KEY = 'assistant.clear.message';
const CLEAR_MESSAGE_UNKNOWN_KEY = 'assistant.clear.message-unknown';
const CLEAR_CONFIRM_KEY = 'assistant.clear.confirm';
const ROLE_USER_KEY = 'assistant.role.user';
const ROLE_ASSISTANT_KEY = 'assistant.role.assistant';
const OWNER_ROLE: AssistantRole = 'User';

@Component({
  selector: 'app-assistant-transcript',
  imports: [TranslateModule, FaIconComponent, NgbTooltip, TimestampPipe, AssistantActionCardComponent, AssistantGreetingSpeakComponent, AssistantMessageSpeakComponent, KcMarkdownComponent, KcChatLineComponent, KcPanelFrameComponent],
  templateUrl: './assistant-transcript.component.html',
  styleUrl: './assistant-transcript.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistantTranscriptComponent {
  readonly fill = input(false);
  readonly closed = output<void>();

  protected readonly turns = inject(AssistantTurnService);
  protected readonly speech = inject(AssistantSpeechService);
  protected readonly greeting = inject(StartGreetingService);
  protected readonly language = inject(LanguageService).language;
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly translate = inject(TranslateService);
  private readonly retention = inject(AssistantRetentionService);
  private askingToClear = false;

  protected readonly icons = ASSISTANT_TRANSCRIPT_ICONS;
  protected readonly role = KcBarRole.LISTEN;
  protected readonly errorKey = computed(() => {
    const code = this.turns.errorCode();
    return code === null ? null : ASSISTANT_ERROR_KEYS[code];
  });
  protected readonly canClear = computed(() => !this.turns.running() && !this.turns.clearing() && this.turns.messages().length > 0);

  protected isOwn(line: AssistantMessage): boolean {
    return line.role === OWNER_ROLE;
  }

  protected isReadable(line: AssistantMessage): boolean {
    return !this.isOwn(line) && line.action === undefined && line.content.trim() !== '' && !this.turns.running();
  }

  protected roleKey(line: AssistantMessage): string {
    return this.isOwn(line) ? ROLE_USER_KEY : ROLE_ASSISTANT_KEY;
  }

  protected skillKey(skill: string): string {
    return Object.hasOwn(ASSISTANT_SKILL_KEYS, skill) ? ASSISTANT_SKILL_KEYS[skill] : ASSISTANT_SKILL_FALLBACK_KEY;
  }

  protected confirmClear(): void {
    if (!this.canClear() || this.askingToClear) return;
    this.askingToClear = true;
    this.retention.keptDays().subscribe((days) => {
      this.askingToClear = false;
      this.askToClear(days);
    });
  }

  private askToClear(days: number | null): void {
    const dialog = openGuardedDialog(this.modal, ConfirmDialogComponent, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          titleKey: CLEAR_TITLE_KEY,
          message: this.translate.instant(days === null ? CLEAR_MESSAGE_UNKNOWN_KEY : CLEAR_MESSAGE_KEY, { days }),
          confirmKey: CLEAR_CONFIRM_KEY,
        }),
    });
    dialog.result.then(
      () => this.turns.clearHistory(),
      () => undefined,
    );
  }
}
