// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The library's voice card with Auditus' answer to where the voice is chosen: while the voice of the shared settings applies here,
 * the choice of the voice is not shown and one sentence in the card says where it is chosen; otherwise the card is the library's.
 * What applies comes with the stored state of the shared AI status, read again each time the card opens; without an answer the choice
 * is shown, and the API refuses another voice while the shared one applies.
 * @param fromHouse - The voice of the shared settings applies here
 */
import { ChangeDetectionStrategy, Component, computed, inject, OnInit } from '@angular/core';
import { SpeechVoiceCardComponent } from '@cogiart/common/speech/voice/speech-voice-card.component';
import { TranslateModule } from '@ngx-translate/core';
import { SharedAiService } from '../../../../application/ai-settings/shared-ai.service';

@Component({
  selector: 'app-speech-voice-card',
  imports: [SpeechVoiceCardComponent, TranslateModule],
  templateUrl: './speech-voice-card.component.html',
  styleUrl: './speech-voice-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.voice-from-house]': 'fromHouse()' },
})
export class AuditusSpeechVoiceCardComponent implements OnInit {
  private readonly shared = inject(SharedAiService);
  protected readonly fromHouse = computed(() => this.shared.status()?.voiceAtHouse === true);

  ngOnInit(): void {
    this.shared.load();
  }
}
