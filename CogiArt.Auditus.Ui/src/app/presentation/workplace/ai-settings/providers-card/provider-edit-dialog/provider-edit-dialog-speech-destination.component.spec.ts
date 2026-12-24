// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { DataSpeechService, SpeechSettings } from '@cogiart/common/speech';
import { throwError } from 'rxjs';
import { AiSettingsPageService } from '../../../../../application/ai-settings/ai-settings-page.service';
import { settle, textOf, typeInto } from '../../../../../testing/dom.testing';
import { modelOf, providerOf } from '../../../../../testing/ai-settings.testing';
import { FakeSpeechApi, LOCAL_SPEECH_SETTINGS } from '../../../../../testing/fake-speech-api.testing';
import { speechTesting } from '../../../../../testing/speech.testing';
import { englishTranslation, useEnglish } from '../../../../../testing/translation.testing';
import { ProviderEditDialogComponent } from './provider-edit-dialog.component';

const OLD_ADDRESS = 'https://api.example.org/v1/';
const NEW_ADDRESS = 'https://proxy.example.org:8443/v1/';

describe('ProviderEditDialogComponent: where the speech input goes', () => {
  let fixture: ComponentFixture<ProviderEditDialogComponent>;
  let host: HTMLElement;

  const open = async (settings: Partial<SpeechSettings>, correcting = false, api: object = new FakeSpeechApi()): Promise<void> => {
    if (api instanceof FakeSpeechApi) api.settingsValue = { ...LOCAL_SPEECH_SETTINGS, ...settings };
    TestBed.configureTestingModule({
      imports: [ProviderEditDialogComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        AiSettingsPageService,
        { provide: NgbActiveModal, useValue: { close: vi.fn(), dismiss: vi.fn() } },
        englishTranslation(),
        api instanceof FakeSpeechApi ? speechTesting(api) : { provide: DataSpeechService, useValue: api },
      ],
    });
    useEnglish();
    const http = TestBed.inject(HttpTestingController);
    TestBed.inject(AiSettingsPageService).load();
    http.expectOne('/api/llm/providers').flush([]);
    http.expectOne('/api/llm/models').flush([modelOf({ providerId: 'openai', isDefault: correcting })]);
    http.expectOne('/api/settings').flush({ noteLanguage: 'de', dailyTokenBudget: 1, tokensUsedToday: 0 });
    fixture = TestBed.createComponent(ProviderEditDialogComponent);
    fixture.componentInstance.configure(providerOf({ providerId: 'openai', baseUrl: OLD_ADDRESS }));
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const typeAddress = async (address: string): Promise<void> => {
    typeInto(host.querySelector('#provider-edit-address') as HTMLInputElement, address);
    await settle(fixture);
  };
  const note = (): string | null => {
    const element = host.querySelector('.speech-destination');
    return element === null ? null : textOf(element);
  };

  it.each([
    ['recordings', { recognitionModel: 'cloud-openai' }, false, 'recordings for speech recognition go to proxy.example.org:8443.'],
    ['dictated texts', { aiCorrection: true }, true, 'dictated texts go to proxy.example.org:8443 for correction.'],
    [
      'both',
      { recognitionModel: 'cloud-openai', aiCorrection: true },
      true,
      'recordings for speech recognition and dictated texts for correction go to proxy.example.org:8443.',
    ],
  ] as const)('names the new host for %s', async (_case, settings, correcting, sentence) => {
    await open(settings, correcting);
    expect(note()).toBeNull();

    await typeAddress(NEW_ADDRESS);

    expect(note()).toBe(`From now on, ${sentence}`);
  });

  it.each([
    ['another recognition model is chosen', { recognitionModel: 'cloud-mistral' }, false],
    ['the default model is this provider but the correction is off', { aiCorrection: false }, true],
    ['the correction is on but the default model is another one', { aiCorrection: true }, false],
    ['speech recognition is off', { engine: 'None', recognitionModel: 'cloud-openai', aiCorrection: true }, true],
  ] as const)('says nothing while %s', async (_case, settings, correcting) => {
    await open(settings, correcting);

    await typeAddress(NEW_ADDRESS);

    expect(note()).toBeNull();
  });

  it('says nothing while only the path changes', async () => {
    await open({ recognitionModel: 'cloud-openai' });

    await typeAddress('https://api.example.org/v2/');

    expect(note()).toBeNull();
  });

  it('says nothing when the speech settings cannot be read', async () => {
    await open({}, false, { settings: () => throwError(() => new Error('unreachable')) });

    await typeAddress(NEW_ADDRESS);

    expect(note()).toBeNull();
  });
});
