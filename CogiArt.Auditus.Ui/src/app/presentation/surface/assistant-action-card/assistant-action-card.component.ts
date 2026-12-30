// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One card of an assistant action in the transcript: what it does (from the fixed value domain; a daily token limit of 0 reads "AI
 * off"), the topics of its notes as Auditus read them, where it stands, and its commands as icons with tooltips: confirm and cancel
 * while it waits, undo after it ran when the server offers it. A voice is named as the voice select names it. The card never shows text of the model. Inside a page of several
 * apps the yes and the undo of the daily token limit, the note language and the reply voice open Auditus' own page instead and send
 * nothing.
 * @param card - The card to show
 * @param busy - Another card command or a turn is running; the commands are disabled
 */
import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { KcRefuseHeldKeyDirective } from '@cogiart/common/core';
import { NgTemplateOutlet } from '@angular/common';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { SessionKindStateService } from '../../../application/session/session-kind-state.service';
import { EMERGENCY_LINK_RESTRICTED_KEY } from '../../../domain/constants/recovery-restriction.constants';
import { actionStateKey, actionTextKey, voiceLabelKey } from '../../../domain/helpers/assistant-action.helper';
import { AssistantActionCard } from '../../../domain/models/assistant/assistant-action-card.interface';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { OwnPageOnlyDirective } from '../../shared/own-page-only/own-page-only.directive';
import { ASSISTANT_ACTION_CARD_ICONS } from './assistant-action-card-icons.constants';
import { ASSISTANT_ACTION_OWN_PAGE_PATHS } from './assistant-action-own-page.constants';

const HOUSE_REFUSED_KEY = 'assistant.action.state.refused-restricted-house';

@Component({
  selector: 'app-assistant-action-card',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, NgTemplateOutlet, FaIconComponent, IconCommandDirective, OwnPageOnlyDirective],
  templateUrl: './assistant-action-card.component.html',
  styleUrl: './assistant-action-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistantActionCardComponent {
  private readonly session = inject(SessionKindStateService);

  readonly card = input.required<AssistantActionCard>();
  readonly busy = input(false);
  readonly confirmed = output<void>();
  readonly cancelled = output<void>();
  readonly undone = output<void>();

  protected readonly icons = ASSISTANT_ACTION_CARD_ICONS;
  protected readonly textKey = computed(() => actionTextKey(this.card()));
  protected readonly valueKey = computed(() => this.voiceKeyOf(this.card().value));
  protected readonly beforeKey = computed(() => this.voiceKeyOf(this.card().before));
  protected readonly stateKey = computed(() => {
    const restricted = this.card().state === 'refused-restricted';
    if (restricted && this.session.emergencyLinkSession()) return EMERGENCY_LINK_RESTRICTED_KEY;
    return restricted && this.session.houseSession() ? HOUSE_REFUSED_KEY : actionStateKey(this.card());
  });
  protected readonly ownPagePath = computed(() => ASSISTANT_ACTION_OWN_PAGE_PATHS[this.card().kind] ?? null);
  protected readonly pending = computed(() => this.card().state === 'pending');

  private voiceKeyOf(value: string | null): string | null {
    return this.card().kind === 'ReplyVoice' && value !== null ? voiceLabelKey(value) : null;
  }
}
