// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { SharedAiService } from '../../../../application/ai-settings/shared-ai.service';
import { AuditusSpeechVoiceCardComponent } from './speech-voice-card.component';

const STATUS_URL = '/api/llm/shared';
const STORED = { engine: 'LocalStt', spokenReplies: true, replyVoice: 'supertonic:F1', aiCorrection: true, recognitionModel: 'parakeet-tdt-0.6b-v3-int8', usableCloudModels: [] };
const SENTENCE = 'You choose the voice in the shared settings.';
const REFUSAL = 'The settings come from the connected app.';

describe('the voice card of Auditus', () => {
  let fixture: ComponentFixture<AuditusSpeechVoiceCardComponent>;
  let http: HttpTestingController;
  let host: HTMLElement;

  const settle = async (): Promise<void> => {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };

  const open = async (): Promise<void> => {
    fixture = TestBed.createComponent(AuditusSpeechVoiceCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle();
    for (const request of http.match('/api/speech/settings')) {
      request.flush(STORED);
    }
    await settle();
  };

  const answer = async (voiceAtHouse: boolean): Promise<void> => {
    http.expectOne(STATUS_URL).flush({ paired: true, locked: false, connectedApps: false, choice: null, voiceAtHouse });
    if (fixture) await settle();
  };

  const shown = (selector: string): boolean => getComputedStyle(host.querySelector(selector) as Element).display !== 'none';

  beforeEach(() => {
    fixture = undefined as unknown as ComponentFixture<AuditusSpeechVoiceCardComponent>;
    TestBed.configureTestingModule({
      imports: [TranslateModule.forRoot()],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', { 'settings.speech.voice-from-house': SENTENCE, 'speech.save-error.managed': REFUSAL });
    translate.use('en');
    http = TestBed.inject(HttpTestingController);
  });

  it('shows the choice of the voice and no sentence while the own voice applies', async () => {
    await open();
    await answer(false);

    expect(shown('#kc-voice-select')).toBe(true);
    expect(shown('label[for="kc-voice-select"]')).toBe(true);
    expect(host.querySelector('#app-voice-from-house')).toBeNull();
  });

  it('shows the sentence in place of the choice while the shared voice applies and keeps the rest of the card', async () => {
    await open();
    await answer(true);

    expect(shown('#kc-voice-select')).toBe(false);
    expect(shown('label[for="kc-voice-select"]')).toBe(false);
    expect(shown('#kc-voice-generated')).toBe(true);
    expect(shown('#kc-voice-replies')).toBe(true);
    expect(host.querySelector('#app-voice-from-house')?.textContent?.trim()).toBe(SENTENCE);
  });

  const expectSentenceAtTheChoice = (): void => {
    const note = host.querySelector('#app-voice-from-house') as HTMLElement;
    expect(note.parentElement).toBe(host.querySelector('#kc-voice-select')?.parentElement);
    expect(note.closest('section.card .card-body')).not.toBeNull();
    expect(note.previousElementSibling?.id).toBe('kc-voice-generated');
    expect(host.querySelectorAll('#app-voice-from-house').length).toBe(1);
  };

  it('puts the sentence inside the card, where the choice stands', async () => {
    await open();
    await answer(true);

    expectSentenceAtTheChoice();
  });

  it('puts the sentence there also when the state is answered before the card has its settings', async () => {
    fixture = TestBed.createComponent(AuditusSpeechVoiceCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle();
    await answer(true);
    for (const request of http.match('/api/speech/settings')) request.flush(STORED);
    await settle();

    expectSentenceAtTheChoice();
  });

  it('keeps the sentence inside the card when the settings of the card cannot be read', async () => {
    fixture = TestBed.createComponent(AuditusSpeechVoiceCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle();
    await answer(true);
    for (const request of http.match('/api/speech/settings')) request.flush(null, { status: 500, statusText: 'Server Error' });
    await settle();

    expect(host.querySelector('#app-voice-from-house')?.closest('section.card .card-body')).not.toBeNull();
  });

  it('reads the state again each time it opens, so a later change of the link shows', async () => {
    TestBed.inject(SharedAiService).load();
    await answer(false);

    await open();
    await answer(true);
    expect(shown('#kc-voice-select')).toBe(false);

    fixture.destroy();
    await open();
    await answer(false);
    expect(shown('#kc-voice-select')).toBe(true);
  });

  it('says that the voice is not chosen here and puts the choice back when a shown choice is refused', async () => {
    await open();
    http.expectOne(STATUS_URL).flush(null, { status: 500, statusText: 'Server Error' });
    await settle();
    const select = host.querySelector('#kc-voice-select') as HTMLSelectElement;

    select.value = 'supertonic:M1';
    select.dispatchEvent(new Event('change'));
    http.expectOne({ method: 'GET', url: '/api/speech/settings' }).flush(STORED);
    await settle();
    http
      .expectOne((request) => request.method === 'PUT' && request.url === '/api/speech/settings')
      .flush({ title: 'speechManagedElsewhere', status: 409 }, { status: 409, statusText: 'Conflict' });
    await settle();

    expect(host.querySelector('#kc-voice-error')?.textContent?.trim()).toBe(REFUSAL);
    expect(select.value).toBe('supertonic:F1');
  });

  it('sends a change of the voice with the engine the server holds at that moment', async () => {
    await open();
    await answer(false);
    const select = host.querySelector('#kc-voice-select') as HTMLSelectElement;

    select.value = 'supertonic:M1';
    select.dispatchEvent(new Event('change'));
    for (const request of http.match({ method: 'GET', url: '/api/speech/settings' })) request.flush({ ...STORED, engine: 'None' });
    await settle();

    const save = http.expectOne({ method: 'PUT', url: '/api/speech/settings' });
    expect(save.request.body).toEqual({ engine: 'None', replyVoice: 'supertonic:M1' });
  });

  it('shows the choice when the state cannot be read', async () => {
    await open();
    http.expectOne(STATUS_URL).flush(null, { status: 500, statusText: 'Server Error' });
    await settle();

    expect(shown('#kc-voice-select')).toBe(true);
    expect(host.querySelector('#app-voice-from-house')).toBeNull();
  });
});
