// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The speaker of an explanation: one button whose icon and label follow the state, so it keeps the keyboard focus. It reads the whole
 * text aloud and shows a stop icon while it reads. While the voice is not ready it stays visible but marked disabled (aria-disabled, so
 * its tooltip with the reason still shows) and a click does nothing.
 * @param explanationId - The id of the explanation; the voice remembers which explanation it reads under this id
 * @param text - The translated explanation text that is read aloud
 */
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { IconCommandDirective } from '../icon-command/icon-command.directive';
import { EXPLANATION_ICONS } from './explanation-icons.constants';

@Component({
  selector: 'app-explanation-speaker',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective],
  templateUrl: './explanation-speaker.component.html',
  styleUrl: './explanation-speaker.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExplanationSpeakerComponent {
  readonly explanationId = input.required<string>();
  readonly text = input.required<string>();

  private readonly speech = inject(AssistantSpeechService);

  protected readonly icons = EXPLANATION_ICONS;
  protected readonly reading = computed(() => this.speech.explanationSpoken() === this.explanationId());
  protected readonly voiceReady = computed(() => this.speech.status()?.ready === true);
  protected readonly speakerLabel = computed(() => {
    if (this.reading()) return 'common.explanation.stop';
    return this.voiceReady() ? 'common.explanation.read' : 'common.explanation.voice-not-ready';
  });

  protected read(): void {
    if (!this.voiceReady()) return;
    this.speech.readExplanation(this.explanationId(), this.text());
  }

  protected stop(): void {
    this.speech.stop();
  }
}
