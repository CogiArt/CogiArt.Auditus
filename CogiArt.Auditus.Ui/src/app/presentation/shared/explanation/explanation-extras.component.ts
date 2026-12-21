// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What Auditus adds to the explanations of the CogiArt.Common library (its explanation extras): the speaker that reads the text
 * aloud and the explain icon of the topic, the same two buttons the explanations of Auditus carry. The library hands in the inputs by
 * name. Without a text (the inline hint of the microphone test) only the explain icon shows; a topic Auditus has no knowledge nugget
 * for gets no icon.
 * @param topic - The topic of the explanation; null where no topic fits
 * @param text - The translated explanation text; null where there is nothing to read
 * @param describedBy - The id of the explanation text; null when there is none
 */
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { isExplainTopic } from '../../../domain/helpers/explain-topic.helper';
import { ExplainButtonComponent } from '../explain-button/explain-button.component';
import { ExplanationSpeakerComponent } from './explanation-speaker.component';

@Component({
  selector: 'app-explanation-extras',
  imports: [ExplanationSpeakerComponent, ExplainButtonComponent],
  templateUrl: './explanation-extras.component.html',
  styleUrl: './explanation-extras.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExplanationExtrasComponent {
  readonly topic = input<string | null>(null);
  readonly text = input<string | null>(null);
  readonly describedBy = input<string | null>(null);

  protected readonly reading = computed(() => {
    const text = this.text();
    const id = this.describedBy();
    return text !== null && id !== null ? { id, text } : null;
  });
  protected readonly explainTopic = computed(() => {
    const topic = this.topic();
    return isExplainTopic(topic) ? topic : null;
  });
}
