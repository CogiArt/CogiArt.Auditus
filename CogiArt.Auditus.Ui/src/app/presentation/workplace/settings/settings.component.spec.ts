// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { answerOwnAi } from '../../../testing/shared-ai.testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { answerLinkedDeviceReads } from '../../../testing/linked-devices.testing';
import { answerChannelPluginReads } from '../../../testing/channel-plugins.testing';
import { answerMcpReads } from '../../../testing/mcp.testing';
import { answerVaultReads } from '../../../testing/vault.testing';
import { TestBed } from '@angular/core/testing';
import { importProvidersFrom } from '@angular/core';
import { TranslateLoader, TranslateModule } from '@ngx-translate/core';
import { kcTranslateLoader, missingRequiredAppKeys } from '@cogiart/common/core';
import { KC_FRAME_OUTSIDE, KcHouseNavService } from '@cogiart/common/frame';
import { SPEECH_REQUIRED_APP_KEYS } from '@cogiart/common/speech';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { cascadedValue } from '../../../../../../common/CogiArt.Common/CogiArt.Common.Ui/src/testing/cascade.testing';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { briefingSettingsOf, modelOf, pollingSettingsOf, providerOf, settingsOf } from '../../../testing/ai-settings.testing';
import { dashboardStatus } from '../../../testing/dashboard.testing';
import { ownerNotificationSettingsOf } from '../../../testing/owner-notifications.testing';
import { settle, textOf } from '../../../testing/dom.testing';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { FirstStepGuideService } from '../../../application/assistant/first-step-guide.service';
import { CORE_LANGUAGES } from '../../../domain/constants/ui-languages.constants';
import { SETTINGS_GUIDE_HIGHLIGHT_CLASS, SETTINGS_GUIDE_HIGHLIGHT_DURATION_PROPERTY, SETTINGS_GUIDE_HIGHLIGHT_MS } from './settings-guide.constants';
import { SettingsComponent } from './settings.component';

const ACCOUNTS = '/api/source-accounts';
const SYNC_LOG = '/api/llm/models/sync-log?limit=20';
const LLM_ADMINISTRATION = '/api/llm/administration';
const POLLING = '/api/settings/polling';
const BRIEFING_SETTINGS = '/api/settings/briefing';
const PIPELINE_STATUS = '/api/pipeline/status';
const SPEECH_SETTINGS = '/api/speech/settings';
const SPEECH_STATUS = '/api/speech/status';
const SPEECH_VOICE = '/api/speech/voice';
const SPEECH_GLOSSARY = '/api/speech/glossary';
const NOTIFICATION_SETTINGS = '/api/owner-notifications/settings';
const MICROSOFT_SETTINGS = '/api/microsoft-sign-in/settings';
const SENDER_BLOCK_RULES = '/api/sender-block-rules';
const PRIVATE_DESTINATIONS = '/api/private-destinations';
const SETTINGS_URL = '/settings';
const CONNECTED_APPS = '/api/app-link/clients';
const ACTION_LOG = '/api/assistant/actions';
const I18N_FOLDER = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..', '..', '..', 'assets', 'i18n');

describe('SettingsComponent', () => {
  let harness: RouterTestingHarness;
  let host: HTMLElement;
  let http: HttpTestingController;
  let scrolled: Element[];
  let speechStatus: object;
  let translation = englishTranslation();

  const answer = (): void => {
    http.expectOne('/api/llm/providers').flush([providerOf()]);
    http.expectOne('/api/llm/models').flush([modelOf({ isDefault: true })]);
    http.expectOne('/api/settings').flush(settingsOf());
    http.expectOne(SYNC_LOG).flush([]);
    http.expectOne(POLLING).flush(pollingSettingsOf());
    http.expectOne(PIPELINE_STATUS).flush(dashboardStatus());
    http.expectOne(BRIEFING_SETTINGS).flush(briefingSettingsOf());
    http.expectOne(ACTION_LOG).flush([]);
    http.expectOne(ACCOUNTS).flush([]);
    http.expectOne(CONNECTED_APPS).flush({ locked: false, linked: false, clients: [] });
    answerOwnAi(http);
  };

  const answerSpeech = (): void => {
    const stored = { engine: 'LocalStt', spokenReplies: true, replyVoice: 'supertonic:F1', aiCorrection: true, recognitionModel: 'parakeet-tdt-0.6b-v3-int8', usableCloudModels: [] };
    for (const request of http.match(SPEECH_SETTINGS)) request.flush(stored);
    const statusRequests = http.match(SPEECH_STATUS);
    expect(statusRequests.length).toBe(2);
    for (const request of statusRequests) request.flush(speechStatus);
    http.expectOne(SPEECH_VOICE).flush({ ready: true, reason: null, spokenReplies: true, replyVoice: 'supertonic:F1' });
    http.expectOne(SPEECH_GLOSSARY).flush({ builtIn: [], own: [] });
    http.expectOne(NOTIFICATION_SETTINGS).flush(ownerNotificationSettingsOf());
    http.expectOne(MICROSOFT_SETTINGS).flush({ ready: true, ownClientId: null });
    http.expectOne(SENDER_BLOCK_RULES).flush([]);
    http.expectOne(PRIVATE_DESTINATIONS).flush({ internetMode: true, locked: false, maxEntries: 20, entries: [] });
    answerMcpReads(http);
    answerVaultReads(http);
  };

  const open = async (url = '/settings', answerNow = true): Promise<void> => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'settings', component: SettingsComponent },
          { path: 'dashboard', children: [] },
        ]),
        translation,
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    host = harness.routeNativeElement as HTMLElement;
    await settle(harness.fixture);
    if (!url.startsWith(SETTINGS_URL)) return;
    answerSpeech();
    if (answerNow) await answerAll();
  };

  const answerAll = async (): Promise<void> => {
    answer();
    await settle(harness.fixture);
  };

  const header = (index: number): HTMLButtonElement => host.querySelectorAll<HTMLButtonElement>('button.section-header')[index];
  const body = (id: string): HTMLElement => host.querySelector(`#${id}`) as HTMLElement;

  beforeEach(() => {
    scrolled = [];
    speechStatus = { engine: 'LocalStt', ready: true, reason: null };
    translation = englishTranslation();
    Element.prototype.scrollIntoView = function (this: Element): void {
      scrolled.push(this);
    };
  });

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      answerLinkedDeviceReads(http);
      answerChannelPluginReads(http);
      for (const request of http.match(CONNECTED_APPS).filter((entry) => !entry.cancelled)) request.flush({ locked: false, linked: false, clients: [] });
      answerMcpReads(http);
      for (const request of http.match(LLM_ADMINISTRATION).filter((entry) => !entry.cancelled)) request.flush({ providerSettingsLocked: false });
      http.verify();
    } finally {
      TestBed.resetTestingModule();
    }
  });

  it('has the headline "Settings" and seven sections in this order: the AI, the speech, the accounts, the pass, the notifications, the external AI tools and the channel vault', async () => {
    await open();

    expect(textOf(host.querySelector('h1'))).toBe('Settings');
    expect(Array.from(host.querySelectorAll('button.section-header')).map((button) => textOf(button))).toEqual([
      'AI',
      'Speech',
      'Accounts',
      'Pass',
      'Notifications',
      'External AI tools (MCP)',
      'Channel vault',
    ]);
    expect(body('settings-section-ai').querySelector('app-ai-settings')).not.toBeNull();
    expect(body('settings-section-accounts').querySelector('app-accounts-card')).not.toBeNull();
    expect(body('settings-section-speech').querySelector('kc-speech-settings-card')).not.toBeNull();
    expect(body('settings-section-speech').querySelector('kc-speech-microphone-test-card')).not.toBeNull();
    expect(body('settings-section-run').querySelector('app-polling-settings-card')).not.toBeNull();
    expect(body('settings-section-run').querySelector('app-briefing-settings-card')).not.toBeNull();
    expect(body('settings-section-run').querySelector('app-change-log-card.container-setting-double')).not.toBeNull();
    expect(body('settings-section-notifications').querySelector('app-owner-notification-settings-card')).not.toBeNull();
    expect(body('settings-section-mcp').querySelector('app-mcp-settings-card')).not.toBeNull();
    expect(body('settings-section-vault').querySelector('app-vault-settings-card')).not.toBeNull();
  });

  it('shows the AI and the speech under the heading for all apps and the rest under Auditus, with the groups one level below', async () => {
    await open();

    const all = host.querySelector('#kc-section-all') as HTMLElement;
    const own = host.querySelector('#kc-section-listen') as HTMLElement;
    const groups = (block: HTMLElement) => Array.from(block.querySelectorAll('app-settings-section-header h3 button')).map((button) => textOf(button));
    expect(groups(all)).toEqual(['AI', 'Speech']);
    expect(textOf(own.querySelector('kc-section-header h2'))).toBe('Auditus');
    expect(groups(own)).toEqual(['Accounts', 'Pass', 'Notifications', 'External AI tools (MCP)', 'Channel vault']);
    expect(host.querySelectorAll('#settings-container h2.settings-section-header').length).toBe(0);
  });

  it('moves the AI and the speech into the section of Auditus inside a house, which shows no section for all apps', async () => {
    await open();
    TestBed.inject(KcHouseNavService).shared.set(true);
    harness.detectChanges();

    const own = host.querySelector('#kc-section-listen') as HTMLElement;
    expect(host.querySelector('#kc-section-all')).toBeNull();
    expect(Array.from(own.querySelectorAll('app-settings-section-header h3 button')).map((button) => textOf(button))).toEqual([
      'AI',
      'Speech',
      'Accounts',
      'Pass',
      'Notifications',
      'External AI tools (MCP)',
      'Channel vault',
    ]);
    expect(host.querySelectorAll('app-ai-settings').length).toBe(1);
    expect(host.querySelectorAll('kc-speech-settings-card').length).toBe(1);

    for (const request of http.match(() => true)) if (!request.cancelled) request.flush(null, { status: 503, statusText: 'unavailable' });
  });

  it('gives the channel vault card the width of the MCP card above it', async () => {
    await open();

    const mcp = body('settings-section-mcp').querySelector('app-mcp-settings-card');
    const vault = body('settings-section-vault').querySelector('app-vault-settings-card');
    expect(vault?.classList.contains('container-setting-double')).toBe(true);
    expect(vault?.className).toBe(mcp?.className);
  });

  it('makes the cards that need more room exactly two columns wide, never the whole width', async () => {
    await open();

    const double = [
      body('settings-section-ai').querySelector('app-sync-log-card') as HTMLElement,
      body('settings-section-mcp').querySelector('app-mcp-settings-card') as HTMLElement,
      body('settings-section-vault').querySelector('app-vault-settings-card') as HTMLElement,
      body('settings-section-run').querySelector('app-change-log-card') as HTMLElement,
    ];
    const sheets = Array.from(document.styleSheets) as CSSStyleSheet[];
    for (const card of double) {
      expect(card.classList.contains('container-setting-double'), card.tagName).toBe(true);
      expect(sheets.map((sheet) => cascadedValue(card, sheet, 'grid-column')).filter((value) => value !== ''), card.tagName).toEqual([]);
    }
  });

  it('holds the closed block "Advanced" for an own Microsoft application id below the accounts card', async () => {
    await open();

    const section = body('settings-section-accounts');
    const block = section.querySelector('app-microsoft-advanced') as HTMLElement;
    expect(block).not.toBeNull();
    expect(block.closest('.container-profilline')).toBeNull();
    expect(section.querySelector('.container-profilline')?.compareDocumentPosition(block)).toBe(Node.DOCUMENT_POSITION_FOLLOWING);
    expect((block.querySelector('details') as HTMLDetailsElement).open).toBe(false);
    expect(textOf(block.querySelector('summary'))).toBe('Advanced');
    expect(textOf(block.querySelector('[data-testid="microsoft-advanced-state"]'))).toBe('At the moment the standard of Auditus applies.');
  });

  it('loads the AI lists and the accounts once, when the page opens, and shows the four cards', async () => {
    await open();

    expect(host.querySelectorAll('app-providers-card, app-models-card, app-general-settings-card, app-accounts-card').length).toBe(4);
    expect(textOf(host.querySelector('app-providers-card'))).toContain('DeepSeek');
    expect(textOf(host.querySelector('app-models-card'))).toContain('Chat');
    expect((host.querySelector('#general-budget') as HTMLInputElement).value).toBe('250000');
  });

  it('opens with every section open, each header naming the body it controls', async () => {
    await open();

    expect(header(0).getAttribute('aria-expanded')).toBe('true');
    expect(header(2).getAttribute('aria-expanded')).toBe('true');
    expect(header(1).getAttribute('aria-expanded')).toBe('true');
    expect(header(1).getAttribute('aria-controls')).toBe('settings-section-speech');
    expect(header(0).getAttribute('aria-controls')).toBe('settings-section-ai');
    expect(header(2).getAttribute('aria-controls')).toBe('settings-section-accounts');
    expect(body('settings-section-ai').hidden).toBe(false);
    expect(body('settings-section-accounts').hidden).toBe(false);
  });

  it('closes and opens a section with its header, keeps the other one, and does not load again', async () => {
    await open();

    header(0).click();
    await settle(harness.fixture);
    expect(header(0).getAttribute('aria-expanded')).toBe('false');
    expect(body('settings-section-ai').hidden).toBe(true);
    expect(body('settings-section-accounts').hidden).toBe(false);

    header(0).click();
    await settle(harness.fixture);
    expect(header(0).getAttribute('aria-expanded')).toBe('true');
    expect(body('settings-section-ai').hidden).toBe(false);
    http.expectNone('/api/llm/providers');
    expect(textOf(host.querySelector('app-providers-card'))).toContain('DeepSeek');
  });

  it('closes all sections and opens them all again with the two commands next to the headline, without loading again', async () => {
    await open();
    const sections = ['ai', 'speech', 'accounts', 'run', 'notifications', 'mcp', 'vault'].map((name) => `settings-section-${name}`);
    const collapseAll = host.querySelector('button.collapse-all') as HTMLButtonElement;
    const expandAll = host.querySelector('button.expand-all') as HTMLButtonElement;
    expect(collapseAll.getAttribute('aria-label')).toBe('Close all sections');
    expect(expandAll.getAttribute('aria-label')).toBe('Open all sections');

    collapseAll.click();
    await settle(harness.fixture);
    expect(sections.every((id) => body(id).hidden)).toBe(true);

    expandAll.click();
    await settle(harness.fixture);
    expect(sections.every((id) => !body(id).hidden)).toBe(true);
    http.expectNone('/api/llm/providers');
  });

  it('offers neither the profile nor the theme nor the page language: they stay on the profile page', async () => {
    await open();

    expect(Array.from(host.querySelectorAll('select')).map((select) => select.id)).toEqual(['general-greeting', 'kc-speech-engine', 'kc-speech-model', 'kc-voice-select', 'kc-microphone-test-device']);
    expect(host.querySelector('kc-appearance-card, app-profile-password')).toBeNull();
  });

  it('shows the name list after the speech recognition and the test of the microphone and the speech recognition as the last card of the speech section, in the width of the other cards', async () => {
    await open();

    const cards = Array.from(body('settings-section-speech').querySelectorAll('.container-profilline > *'));
    expect(cards.map((card) => card.tagName.toLowerCase())).toEqual([
      'kc-speech-settings-card',
      'kc-speech-glossary-card',
      'app-speech-voice-card',
      'kc-speech-microphone-test-card',
    ]);
    expect(cards.every((card) => card.classList.contains('container-setting-small'))).toBe(true);
    expect(textOf(cards[1].querySelector('h3'))).toBe('Name list');
    expect(textOf(cards[3].querySelector('h3'))).toBe('Microphone & speech recognition test');
  });

  it('words the texts of the speech cards in Auditus\'s own language, which wins over the wording of the library', async () => {
    await open();

    expect(textOf(host.querySelector('#kc-microphone-test-hint'))).toBe(
      'Auditus does not store the recording. It goes to Auditus and on to your Klacks.Stt, or to the cloud provider when you chose a cloud model.',
    );
  });

  describe.each([...CORE_LANGUAGES])('the language file %s', (language) => {
    it('holds every text the speech cards of the library ask the app to word', () => {
      const texts = JSON.parse(readFileSync(join(I18N_FOLDER, `${language}.json`), 'utf8')) as Record<string, string>;

      expect(SPEECH_REQUIRED_APP_KEYS.length).toBeGreaterThan(0);
      expect(missingRequiredAppKeys(texts, SPEECH_REQUIRED_APP_KEYS)).toEqual([]);
    });
  });

  it('shows the hidden senders and then the approved private destinations after the accounts card in the accounts section, each in the width of a small card', async () => {
    await open();

    const cards = Array.from(body('settings-section-accounts').querySelectorAll('.container-profilline > *'));
    expect(cards.map((card) => card.tagName.toLowerCase())).toEqual(['app-accounts-card', 'app-sender-block-card', 'app-private-destinations-card', 'app-channel-plugins-card']);
    expect(cards[1].classList.contains('container-setting-small')).toBe(true);
    expect(textOf(cards[1].querySelector('h3'))).toBe('Hidden senders');
    expect(cards[2].className).toBe(cards[1].className);
    expect(textOf(cards[2].querySelector('h3'))).toBe('Approved private destinations');
    expect(textOf(cards[2].querySelector('#private-destinations-empty'))).toBe('Nothing approved yet.');
  });

  it('gives the accounts card the anchor "accounts" and does not scroll without the fragment', async () => {
    await open();

    expect(host.querySelector('app-accounts-card')?.id).toBe('accounts');
    expect(scrolled).toEqual([]);
  });

  it('shows the missing speech models with size and source and asks for them only on the button', async () => {
    const models = [
      { id: 'parakeet-tdt-0.6b-v3-int8', sizeBytes: 487_638_082, source: 'https://models.example/parakeet', licence: 'CC-BY-4.0 (NVIDIA)', state: 'Missing' },
      { id: 'supertonic-3-int8', sizeBytes: 128_774_318, source: 'models.example/voice', licence: 'BigScience OpenRAIL-M (Supertone)', state: 'Missing' },
    ];
    speechStatus = { engine: 'LocalStt', ready: true, reason: null, missingModels: models };
    translation = importProvidersFrom(
      TranslateModule.forRoot({ loader: { provide: TranslateLoader, useFactory: () => kcTranslateLoader(new BundledTranslateLoader(), 'Auditus') } }),
    );
    await open();
    await vi.waitFor(async () => {
      await settle(harness.fixture);
      expect(textOf(host.querySelector('#kc-speech-models'))).toContain('These speech models are still missing');
    });

    const card = textOf(host.querySelector('kc-speech-settings-card #kc-speech-models'));
    for (const model of models) expect(card).toContain(model.source);
    expect(card).toMatch(/About \d+ MB from/);
    const button = host.querySelector('#kc-speech-models-install') as HTMLButtonElement;
    expect(textOf(button)).toMatch(/^Load models \(\d+ MB\)$/);
    http.expectNone('/api/speech/models/install');

    button.click();
    const install = http.expectOne('/api/speech/models/install');
    expect(install.request.method).toBe('POST');
    expect(install.request.body).toEqual({ modelIds: models.map((model) => model.id) });
    speechStatus = { engine: 'LocalStt', ready: true, reason: null };
    install.flush(null, { status: 202, statusText: 'Accepted' });
    await settle(harness.fixture);
    const stored = { engine: 'LocalStt', spokenReplies: true, replyVoice: 'supertonic:F1', aiCorrection: true, recognitionModel: 'parakeet-tdt-0.6b-v3-int8', usableCloudModels: [] };
    for (let round = 0; round < 3; round++) {
      for (const request of http.match(SPEECH_SETTINGS)) request.flush(stored);
      for (const request of http.match(SPEECH_STATUS)) request.flush(speechStatus);
      for (const request of http.match(SPEECH_VOICE)) request.flush({ ready: true, reason: null, spokenReplies: true, replyVoice: 'supertonic:F1' });
      await settle(harness.fixture);
    }

    expect(host.querySelector('#kc-speech-models')).toBeNull();
  });

  it('gives the speech card the anchor "speech" and does not scroll without the fragment', async () => {
    await open();

    expect(host.querySelector('kc-speech-settings-card')?.id).toBe('speech');
    expect(textOf(host.querySelector('#kc-speech-title'))).toBe('Speech recognition');
    expect(scrolled).toEqual([]);
  });

  it('keeps the speech card when its section is closed and opened again, without loading again', async () => {
    await open();

    header(1).click();
    await settle(harness.fixture);
    expect(body('settings-section-speech').hidden).toBe(true);
    header(1).click();
    await settle(harness.fixture);

    expect(body('settings-section-speech').hidden).toBe(false);
    http.expectNone(SPEECH_SETTINGS);
    expect(host.querySelector('#kc-speech-engine')).not.toBeNull();
  });

  describe('a link with the fragment "speech"', () => {
    it('scrolls to the speech card', async () => {
      await open('/settings#speech');

      expect(scrolled.map((element) => element.id)).toContain('speech');
    });

    it('scrolls once more when the AI and the accounts section have their first answer', async () => {
      await open('/settings#speech', false);
      expect(scrolled.map((element) => element.id)).toEqual(['speech']);

      await answerAll();

      expect(scrolled.map((element) => element.id)).toEqual(['speech', 'speech']);
    });

    it('keeps the card in view when a card above it grows later, until the owner scrolls', async () => {
      let grow: () => void = () => undefined;
      vi.stubGlobal(
        'ResizeObserver',
        class {
          private watching = false;
          constructor(callback: () => void) {
            grow = () => {
              if (this.watching) callback();
            };
          }
          observe(): void {
            this.watching = true;
          }
          unobserve(): void {
            this.watching = false;
          }
          disconnect(): void {
            this.watching = false;
          }
        },
      );
      await open('/settings#speech');
      const before = scrolled.length;

      grow();
      expect(scrolled.slice(before).map((element) => element.id)).toEqual(['speech']);

      document.dispatchEvent(new Event('wheel'));
      grow();
      expect(scrolled.length).toBe(before + 1);
      vi.unstubAllGlobals();
    });

    it('opens the speech section first when it was closed', async () => {
      await open();
      header(1).click();
      await settle(harness.fixture);
      expect(body('settings-section-speech').hidden).toBe(true);

      await harness.navigateByUrl('/settings#speech');
      await settle(harness.fixture);

      expect(header(1).getAttribute('aria-expanded')).toBe('true');
      expect(body('settings-section-speech').hidden).toBe(false);
      expect(scrolled.map((element) => element.id)).toEqual(['speech']);
    });
  });

  describe('the external AI tools section', () => {
    it('is the last section, open when the page opens, and its card loads on its own without a scroll', async () => {
      await open();

      expect(header(5).getAttribute('aria-expanded')).toBe('true');
      expect(header(5).getAttribute('aria-controls')).toBe('settings-section-mcp');
      expect(textOf(body('settings-section-mcp').querySelector('h3'))).toBe('External AI tools (MCP)');
      expect(scrolled).toEqual([]);
    });

    it('closes and opens with its header and stays in the page while closed', async () => {
      await open();

      header(5).click();
      await settle(harness.fixture);
      expect(body('settings-section-mcp').hidden).toBe(true);
      expect(body('settings-section-mcp').querySelector('app-mcp-settings-card')).not.toBeNull();

      header(5).click();
      await settle(harness.fixture);
      expect(body('settings-section-mcp').hidden).toBe(false);
    });
  });

  describe('the channel vault section', () => {
    it('is the last section, open when the page opens, and its card loads on its own without a scroll', async () => {
      await open();

      expect(header(6).getAttribute('aria-expanded')).toBe('true');
      expect(header(6).getAttribute('aria-controls')).toBe('settings-section-vault');
      expect(textOf(body('settings-section-vault').querySelector('h3'))).toBe('Channel vault');
      expect(scrolled).toEqual([]);
    });

    it('closes and opens with its header and stays in the page while closed', async () => {
      await open();

      header(6).click();
      await settle(harness.fixture);
      expect(body('settings-section-vault').hidden).toBe(true);
      expect(body('settings-section-vault').querySelector('app-vault-settings-card')).not.toBeNull();

      header(6).click();
      await settle(harness.fixture);
      expect(body('settings-section-vault').hidden).toBe(false);
    });
  });

  describe('the notifications section', () => {
    it('sits beside nothing else, with the card in the width of the other settings cards', async () => {
      await open();

      const card = body('settings-section-notifications').querySelector('app-owner-notification-settings-card') as HTMLElement;
      expect(card.id).toBe('notifications');
      expect(card.classList.contains('container-setting-small')).toBe(true);
      expect(header(4).getAttribute('aria-controls')).toBe('settings-section-notifications');
    });

    it('opens and scrolls to the card for a link with the fragment "notifications"', async () => {
      await open();
      header(4).click();
      await settle(harness.fixture);
      expect(body('settings-section-notifications').hidden).toBe(true);

      await harness.navigateByUrl('/settings#notifications');
      await settle(harness.fixture);

      expect(header(4).getAttribute('aria-expanded')).toBe('true');
      expect(body('settings-section-notifications').hidden).toBe(false);
      expect(scrolled.map((element) => element.id)).toEqual(['notifications']);
    });

    it('scrolls to the AI section for a link with the fragment "ai", which the bell uses for a used-up budget', async () => {
      await open('/settings#ai', false);

      expect(scrolled.map((element) => element.id)).toEqual(['ai']);
      await answerAll();
    });
  });

  describe('a link with the fragment "accounts"', () => {
    it('scrolls to the accounts card', async () => {
      await open('/settings#accounts', false);

      expect(scrolled.map((element) => element.id)).toEqual(['accounts']);
      await answerAll();
    });

    it('scrolls once more when both sections have their first answer, because the cards above grow and push the accounts card down', async () => {
      await open('/settings#accounts', false);
      expect(scrolled.length).toBe(1);

      http.expectOne('/api/llm/providers').flush([providerOf()]);
      http.expectOne('/api/llm/models').flush([modelOf({ isDefault: true })]);
      http.expectOne('/api/settings').flush(settingsOf());
      http.expectOne(SYNC_LOG).flush([]);
      http.expectOne(POLLING).flush(pollingSettingsOf());
      http.expectOne(PIPELINE_STATUS).flush(dashboardStatus());
      http.expectOne(BRIEFING_SETTINGS).flush(briefingSettingsOf());
      http.expectOne(ACTION_LOG).flush([]);
      await settle(harness.fixture);
      expect(scrolled.length).toBe(1);

      http.expectOne(ACCOUNTS).flush([]);
      await settle(harness.fixture);

      answerOwnAi(http);
      expect(scrolled.map((element) => element.id)).toEqual(['accounts', 'accounts']);
      expect(host.querySelector('#general-budget')).not.toBeNull();
    });

    it('scrolls again also when the lists failed to load, and then never again on its own', async () => {
      await open('/settings#accounts', false);

      http.expectOne('/api/llm/providers').error(new ProgressEvent('error'));
      http.expectOne('/api/llm/models').error(new ProgressEvent('error'));
      http.expectOne('/api/settings').error(new ProgressEvent('error'));
      http.expectOne(SYNC_LOG).error(new ProgressEvent('error'));
      http.expectOne(POLLING).error(new ProgressEvent('error'));
      http.expectOne(PIPELINE_STATUS).error(new ProgressEvent('error'));
      http.expectOne(BRIEFING_SETTINGS).error(new ProgressEvent('error'));
      http.expectOne(ACTION_LOG).error(new ProgressEvent('error'));
      http.expectOne(ACCOUNTS).error(new ProgressEvent('error'));
      await settle(harness.fixture);
      header(0).click();
      await settle(harness.fixture);

      answerOwnAi(http);
      expect(scrolled.map((element) => element.id)).toEqual(['accounts', 'accounts']);
    });

    it('does not scroll a second time when the page was already loaded', async () => {
      await open();
      await harness.navigateByUrl('/settings#accounts');
      await settle(harness.fixture);

      expect(scrolled.map((element) => element.id)).toEqual(['accounts']);
    });

    it('opens the accounts section first when it was closed', async () => {
      await open();
      header(2).click();
      await settle(harness.fixture);
      expect(body('settings-section-accounts').hidden).toBe(true);

      await harness.navigateByUrl('/settings#accounts');
      await settle(harness.fixture);

      expect(header(2).getAttribute('aria-expanded')).toBe('true');
      expect(body('settings-section-accounts').hidden).toBe(false);
      expect(scrolled.map((element) => element.id)).toEqual(['accounts']);
    });

    it('ignores any other fragment', async () => {
      await open('/settings#other');

      expect(scrolled).toEqual([]);
    });
  });

  describe('the start greeting leads the owner to a first step', () => {
    afterEach(() => {
      vi.useRealTimers();
    });

    const highlighted = (): Element[] => Array.from(host.querySelectorAll(`.${SETTINGS_GUIDE_HIGHLIGHT_CLASS}`));
    const lead = async (step: 'ConnectAi' | 'ConnectSource'): Promise<void> => {
      TestBed.inject(FirstStepGuideService).lead(step);
      await settle(harness.fixture);
    };

    it('comes from another page: opens /settings#ai, then highlights the providers card and focuses "add provider"', async () => {
      await open('/dashboard', false);
      await lead('ConnectAi');
      host = harness.routeNativeElement as HTMLElement;
      answerSpeech();
      await answerAll();

      expect(TestBed.inject(Router).url).toBe('/settings#ai');
      expect(highlighted()).toEqual([host.querySelector('app-providers-card section.card')]);
      expect(document.activeElement).toBe(host.querySelector('button.add-provider'));
    });

    it('opens the AI section, waits for the last scroll, then highlights the providers card and focuses "add provider"', async () => {
      await open('/settings', false);
      await lead('ConnectAi');

      expect(scrolled.map((element) => element.id)).toContain('ai');
      expect(highlighted()).toEqual([]);

      await answerAll();

      expect(highlighted()).toEqual([host.querySelector('app-providers-card section.card')]);
      expect(document.activeElement).toBe(host.querySelector('button.add-provider'));
      expect(TestBed.inject(FirstStepGuideService).target()).toBeNull();
    });

    it('also does it when the page is already open at that fragment, and the highlight with its duration goes away after it', async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      await open('/settings#accounts');
      await lead('ConnectSource');

      const card = host.querySelector('app-accounts-card section.card') as HTMLElement;
      expect(highlighted()).toEqual([card]);
      expect(card.style.getPropertyValue(SETTINGS_GUIDE_HIGHLIGHT_DURATION_PROPERTY)).toBe(`${SETTINGS_GUIDE_HIGHLIGHT_MS}ms`);
      expect(document.activeElement).toBe(host.querySelector('button.add-mailbox'));

      vi.advanceTimersByTime(SETTINGS_GUIDE_HIGHLIGHT_MS);

      expect(highlighted()).toEqual([]);
      expect(card.style.getPropertyValue(SETTINGS_GUIDE_HIGHLIGHT_DURATION_PROPERTY)).toBe('');
    });

    it('clears the timer of the highlight when the page goes away', async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      await open('/settings#accounts');
      await lead('ConnectSource');
      const card = host.querySelector('app-accounts-card section.card') as HTMLElement;

      harness.fixture.destroy();
      vi.advanceTimersByTime(SETTINGS_GUIDE_HIGHLIGHT_MS);

      expect(card.classList.contains(SETTINGS_GUIDE_HIGHLIGHT_CLASS)).toBe(true);
    });

    it('focuses the section itself when its control is missing, so the focus does not fall back to the page', async () => {
      await open('/settings', false);
      await lead('ConnectAi');
      host.querySelector('button.add-provider')?.remove();

      await answerAll();

      const section = host.querySelector('#ai') as HTMLElement;
      expect(document.activeElement).toBe(section);
      expect(section.getAttribute('tabindex')).toBe('-1');
      expect(highlighted()).toEqual([]);
    });

    it('gives a plain link with a fragment no highlight and no focus', async () => {
      await open('/settings#ai');

      expect(highlighted()).toEqual([]);
      expect(document.activeElement).not.toBe(host.querySelector('button.add-provider'));
    });
  });
});

describe('SettingsComponent inside a page of several apps', () => {
  const outside = { ownAddress: 'https://auditus.example.org', report: () => undefined, onAction: () => () => undefined, othersUnsaved: () => false, toast: () => undefined, confirm: () => Promise.resolve() };

  const render = async (inHouse = false): Promise<{ host: HTMLElement; redraw: () => Promise<void> }> => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), englishTranslation(), { provide: KC_FRAME_OUTSIDE, useValue: outside }],
    });
    useEnglish();
    if (inHouse) TestBed.inject(KcHouseNavService).shared.set(true);
    const fixture = TestBed.createComponent(SettingsComponent);
    await settle(fixture);
    return { host: fixture.nativeElement as HTMLElement, redraw: () => settle(fixture) };
  };

  it.each([false, true])('shows of AI and speech only what that page does not have (inside a house: %s)', async (inHouse) => {
    const { host } = await render(inHouse);
    const requests = TestBed.inject(HttpTestingController).match(() => true);
    const groups = Array.from(host.querySelectorAll('app-settings-section-header h3 button')).map((button) => textOf(button));

    expect(groups).toEqual(['Analysis', 'Microphone test and voice', 'Accounts', 'Pass', 'Notifications', 'External AI tools (MCP)', 'Channel vault']);
    expect(host.querySelectorAll('app-ai-settings app-general-settings-card').length).toBe(1);
    expect(host.querySelectorAll('kc-speech-microphone-test-card').length).toBe(1);
    expect(host.querySelectorAll('kc-speech-voice-card').length).toBe(1);
    expect(
      host.querySelector('#settings-headline, app-providers-card, app-models-card, app-connected-apps, app-sync-log-card, kc-speech-settings-card, kc-speech-glossary-card'),
    ).toBeNull();
    expect(requests.filter((request) => !request.cancelled).map((request) => request.request.url).filter((url) => url.startsWith('/api/llm'))).toEqual(['/api/llm/shared']);
    expect(requests.map((request) => request.request.url)).toContain('/api/settings');
  });

  it('holds what the voice card stores and leaves what only listens or stays in this browser', async () => {
    const { host, redraw } = await render();
    const view = vi.spyOn(window, 'open').mockReturnValue(null);
    for (const request of TestBed.inject(HttpTestingController).match('/api/speech/settings')) {
      request.flush({ engine: 'LocalStt', spokenReplies: true, replyVoice: 'supertonic:F1', aiCorrection: true, recognitionModel: 'parakeet-tdt-0.6b-v3-int8', usableCloudModels: [] });
    }
    await redraw();
    const passes = (selector: string): boolean => {
      const event = new MouseEvent('pointerdown', { bubbles: true, cancelable: true });
      (host.querySelector(selector) as HTMLElement).dispatchEvent(event);
      return !event.defaultPrevented;
    };

    for (const free of ['#kc-voice-sample', '#kc-voice-status-refresh', '#kc-voice-barge-in', 'label[for="kc-voice-barge-in"]', '#kc-voice-replies', 'label[for="kc-voice-replies"]']) {
      expect(passes(free), free).toBe(true);
    }
    expect(passes('#kc-voice-select')).toBe(false);
    (host.querySelector('#kc-voice-select') as HTMLElement).click();
    expect(view).toHaveBeenCalledWith('https://auditus.example.org/settings#speech', '_blank', 'noopener,noreferrer');
    view.mockRestore();
  });

  it('switches reading aloud where the card stands, by its own route', async () => {
    const { host, redraw } = await render();
    const http = TestBed.inject(HttpTestingController);
    const view = vi.spyOn(window, 'open').mockReturnValue(null);
    for (const request of http.match('/api/speech/settings')) {
      request.flush({ engine: 'LocalStt', spokenReplies: true, replyVoice: 'supertonic:F1', aiCorrection: true, recognitionModel: 'parakeet-tdt-0.6b-v3-int8', usableCloudModels: [] });
    }
    await redraw();

    (host.querySelector('#kc-voice-replies') as HTMLInputElement).click();

    const saved = http.expectOne('/api/speech/voice/spoken-replies');
    expect(saved.request.method).toBe('PUT');
    expect(saved.request.body).toEqual({ spokenReplies: false });
    http.expectNone('/api/speech/settings');
    expect(view).not.toHaveBeenCalled();
    view.mockRestore();
  });

  it.each([false, true])('shows the log of changes in the pass section and lets it be read again there (inside a house: %s)', async (inHouse) => {
    const { host, redraw } = await render(inHouse);
    const http = TestBed.inject(HttpTestingController);
    for (const request of http.match('/api/assistant/actions')) request.flush([]);
    await redraw();
    const view = vi.spyOn(window, 'open').mockReturnValue(null);

    const card = host.querySelector('#settings-section-run app-change-log-card') as HTMLElement;
    expect(textOf(card.querySelector('#change-log-title'))).toBe('Log: changes');
    (card.querySelector('#change-log-reload') as HTMLButtonElement).click();

    expect(http.expectOne('/api/assistant/actions').request.method).toBe('GET');
    expect(view).not.toHaveBeenCalled();
    view.mockRestore();
  });

  it('lets the pass section be used where it stands and holds the sections that give access', async () => {
    const { host } = await render();
    const view = vi.spyOn(window, 'open').mockReturnValue(null);
    const passes = (selector: string): boolean => {
      const probe = document.createElement('button');
      (host.querySelector(selector) as HTMLElement).appendChild(probe);
      const event = new MouseEvent('pointerdown', { bubbles: true, cancelable: true });
      probe.dispatchEvent(event);
      probe.remove();
      return !event.defaultPrevented;
    };

    expect(passes('#settings-section-run')).toBe(true);
    for (const held of ['#settings-section-accounts', '#settings-section-notifications', '#settings-section-mcp', '#settings-section-vault', '#settings-section-ai']) {
      expect(passes(held), held).toBe(false);
    }
    view.mockRestore();
  });

  it('keeps title to that page and keeps the own sections with their cards', async () => {
    const { host } = await render();

    expect(host.querySelector('#settings-headline')).toBeNull();
    for (const card of ['app-accounts-card', 'app-polling-settings-card', 'app-owner-notification-settings-card', 'app-mcp-settings-card', 'app-vault-settings-card']) {
      expect(host.querySelector(card), card).not.toBeNull();
    }
    expect(host.querySelector('kc-own-page-note')).toBeNull();
  });

  it('closes and opens its sections when that page asks for all', async () => {
    const { host, redraw } = await render();
    const accounts = () => (host.querySelector('#settings-section-accounts') as HTMLElement).hidden;
    document.body.appendChild(host);

    document.dispatchEvent(new CustomEvent('kc-fold-all', { detail: { open: false } }));
    await redraw();

    expect(accounts()).toBe(true);
    host.remove();
  });
});
