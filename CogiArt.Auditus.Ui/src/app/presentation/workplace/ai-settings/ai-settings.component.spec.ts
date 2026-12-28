// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationRef } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { modelOf, providerOf, settingsOf } from '../../../testing/ai-settings.testing';
import { settle, textOf } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { speechTesting } from '../../../testing/speech.testing';
import { AiSettingsComponent } from './ai-settings.component';

const SYNC_LOG = '/api/llm/models/sync-log?limit=20';
const LLM_ADMINISTRATION = '/api/llm/administration';

describe('AiSettingsComponent', () => {
  let fixture: ComponentFixture<AiSettingsComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [AiSettingsComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), englishTranslation(), speechTesting()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AiSettingsComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
  };

  const answer = async (failing: 'providers' | 'models' | 'settings' | 'syncLog' | null = null, withLog = true): Promise<void> => {
    const reply = (url: string, body: object, key: string): void => {
      const request = http.expectOne(url);
      if (failing === key) {
        request.flush(null, { status: 500, statusText: 'Server Error' });
      } else {
        request.flush(body);
      }
    };
    reply('/api/llm/providers', [providerOf()], 'providers');
    reply('/api/llm/models', [modelOf({ isDefault: true })], 'models');
    reply('/api/settings', settingsOf(), 'settings');
    if (withLog) reply(SYNC_LOG, [], 'syncLog');
    if (withLog) answerConnectedApps();
    await settle(fixture);
  };

  const answerConnectedApps = (choice: object | null = null): void => {
    http.expectOne('/api/llm/shared').flush({ paired: true, locked: false, connectedApps: false, choice });
    http.expectOne('/api/app-link/clients').flush({ locked: false, linked: false, clients: [] });
  };

  afterEach(() => {
    TestBed.inject(NgbModal).dismissAll();
    for (const request of http.match(LLM_ADMINISTRATION).filter((entry) => !entry.cancelled)) request.flush({ providerSettingsLocked: false });
    http.verify();
  });

  it('asks once, when it opens, whether the IT locked the AI providers', async () => {
    await create();
    await answer();

    expect(http.match(LLM_ADMINISTRATION).length).toBe(1);
  });

  it('tells that the chosen provider receives the text of the mails, and has no page title of its own', async () => {
    await create();
    await answer();

    expect(host.querySelector('h1')).toBeNull();
    expect(textOf(host.querySelector('.intro'))).toContain('Auditus has mails and, in the mode "Summarise with AI", chat messages summarised by the chosen AI provider.');
    expect(textOf(host.querySelector('#ai-intro-details-toggle'))).toBe('What goes to the AI provider');
    const intro = textOf(host.querySelector('#ai-intro-details'));
    expect(intro).toContain(
      'the chosen provider receives the text of your mails and, for these Slack accounts, the text of the chat message, up to three earlier messages of the same conversation (which can be from other people), the display names of their senders, the time of the message and, where there is one, the name of the conversation.',
    );
    expect(intro).toContain('Slack, Mastodon, Telegram, Hacker News, Discourse and Misskey accounts in the mode "Only notify" send nothing to the provider.');
    expect(intro).toContain('For these Misskey accounts it receives the text of the note or chat message');
    expect(intro).toContain('never an id or the address of your server, and no earlier messages');
    expect(intro).toContain(
      'For these Telegram accounts it receives the text of the message, the display name of the sender, the time and the name of the chat, and as context, for a direct message, up to five earlier messages of the chat (also your own) or, for a reply in a group, the message it answers.',
    );
    expect(intro).toContain('the text of the post (only the warning line when the post has a content warning)');
    expect(intro).toContain('but never the address of the sender, the name of your instance or any id, and no earlier messages');
  });

  it('loads providers, models and settings when it opens, and shows the three cards with their data', async () => {
    await create();
    expect(textOf(host.querySelector('.status'))).toBe('Loading …');

    await answer();

    expect(textOf(host.querySelector('.status'))).toBe('');
    expect(textOf(host.querySelector('app-providers-card .rows'))).toContain('DeepSeek');
    expect(textOf(host.querySelector('app-models-card .rows'))).toContain('deepseek-chat');
    expect((host.querySelector('app-general-settings-card #general-budget') as HTMLInputElement).value).toBe('250000');
  });

  it('shows the lists that loaded and names the one that failed, with a way to load again', async () => {
    await create();
    await answer('models');

    expect(textOf(host.querySelector('.load-error'))).toContain('That did not work');
    expect(textOf(host.querySelector('app-providers-card .rows'))).toContain('DeepSeek');

    (host.querySelector('.load-error button') as HTMLButtonElement).click();
    await settle(fixture);
    await answer(null, false);

    expect(host.querySelector('.load-error')).toBeNull();
    expect(textOf(host.querySelector('app-models-card .rows'))).toContain('deepseek-chat');
  });

  it('lays the six small cards out in one row that wraps with the width, the log of the model update last', async () => {
    await create();
    await answer();

    const rows = Array.from(host.querySelectorAll('.container-profilline'));
    expect(rows.length).toBe(1);
    expect(Array.from(rows[0].children).map((card) => card.tagName.toLowerCase())).toEqual([
      'app-shared-ai-card',
      'app-providers-card',
      'app-models-card',
      'app-general-settings-card',
      'app-connected-apps',
      'app-sync-log-card',
    ]);
    expect(Array.from(rows[0].children).every((card) => card.classList.contains('container-setting-small'))).toBe(true);
  });

  describe('the log of the model update', () => {
    it('loads it once when the section opens, together with the three lists, and shows its rows in its own card', async () => {
      await create();
      http.expectOne('/api/llm/providers').flush([providerOf()]);
      http.expectOne('/api/llm/models').flush([modelOf({ isDefault: true })]);
      http.expectOne('/api/settings').flush(settingsOf());
      http.expectOne({ method: 'GET', url: SYNC_LOG }).flush([
        {
          id: 'a',
          providerId: 'deepseek',
          providerName: 'DeepSeek',
          syncedAt: '2026-11-29T10:00:00Z',
          newModelsCount: 1,
          failedModelsCount: 0,
          deactivatedModelsCount: 0,
          newModelNames: ['Chat 2'],
          failedModelNames: [],
          deactivatedModelNames: [],
          modelTestResults: [],
        },
      ]);
      answerConnectedApps();
      await settle(fixture);

      expect(textOf(host.querySelector('app-sync-log-card .provider-name'))).toBe('DeepSeek');
    });

    it('shows its own error text in its card and not in the alert of the page when only the log fails to load', async () => {
      await create();
      await answer('syncLog');

      expect(host.querySelector('.load-error:not(app-sync-log-card .load-error)')).toBeNull();
      expect(textOf(host.querySelector('app-sync-log-card .load-error'))).toContain('The list of updates could not be loaded.');
      expect(textOf(host.querySelector('app-models-card .rows'))).toContain('deepseek-chat');
    });
  });

  describe('the warning about the default model', () => {
    const answerWith = async (providers: object[], models: object[]): Promise<void> => {
      http.expectOne('/api/llm/providers').flush(providers);
      http.expectOne('/api/llm/models').flush(models);
      http.expectOne('/api/settings').flush(settingsOf());
      http.expectOne(SYNC_LOG).flush([]);
      answerConnectedApps();
      await settle(fixture);
    };
    const warning = (): string => textOf(host.querySelector('.readiness-warning'));

    it('says nothing while the lists load and when the default model can write notes', async () => {
      await create();
      expect(host.querySelector('.readiness-warning')).toBeNull();

      await answer();

      expect(host.querySelector('.readiness-warning')).toBeNull();
    });

    it('says at the top, with the reason and what to do, that no notes are written when the provider is off', async () => {
      await create();
      await answerWith([providerOf({ isEnabled: false })], [modelOf({ isDefault: true })]);

      expect(warning()).toContain('Auditus cannot write any notes at the moment');
      expect(warning()).toContain('the provider "DeepSeek" of the default model "Chat" is switched off');
      expect(host.querySelector('.readiness-warning')?.getAttribute('role')).toBe('alert');
      expect(host.querySelector('.readiness-warning')?.compareDocumentPosition(host.querySelector('app-providers-card') as Node)).toBe(
        Node.DOCUMENT_POSITION_FOLLOWING,
      );
    });

    it('names a missing default model', async () => {
      await create();
      await answerWith([providerOf()], [modelOf({ isDefault: false })]);

      expect(warning()).toContain('no model is chosen as the default');
    });

    it('names a missing key', async () => {
      await create();
      await answerWith([providerOf({ hasApiKey: false })], [modelOf({ isDefault: true })]);

      expect(warning()).toContain('no key is stored for the provider "DeepSeek"');
    });

    it('says nothing about the own default model while a model of the common settings is chosen', async () => {
      await create();
      http.expectOne('/api/llm/providers').flush([]);
      http.expectOne('/api/llm/models').flush([]);
      http.expectOne('/api/settings').flush(settingsOf());
      http.expectOne(SYNC_LOG).flush([]);
      answerConnectedApps({ providerId: 'p1', providerName: 'Invented', address: 'https://x.example.test', modelId: 'm', modelName: 'M', apiModelId: 'm-1', pause: 'None' });
      await settle(fixture);

      expect(host.querySelector('.readiness-warning')).toBeNull();
    });

    it('says nothing when a list failed, rather than a wrong warning', async () => {
      await create();
      await answer('providers');

      expect(host.querySelector('.readiness-warning')).toBeNull();
    });
  });

  describe('the own providers beside the AI of the common settings', () => {
    const chosen = (pause = 'None'): object => ({
      providerId: 'p1',
      providerName: 'Invented',
      address: 'https://x.example.test',
      modelId: 'm',
      modelName: 'M',
      apiModelId: 'm-1',
      pause,
    });
    const RESTING = "Auditus' own providers are resting.";
    const lists = (): void => {
      http.expectOne('/api/llm/providers').flush([providerOf()]);
      http.expectOne('/api/llm/models').flush([modelOf({ isDefault: true })]);
      http.expectOne('/api/settings').flush(settingsOf());
      http.expectOne(SYNC_LOG).flush([]);
      http.expectOne('/api/app-link/clients').flush({ locked: false, linked: false, clients: [] });
    };
    const openWith = async (choice: object | null, connectedApps = false): Promise<void> => {
      await create();
      lists();
      http.expectOne('/api/llm/shared').flush({ paired: true, locked: false, connectedApps, choice });
      await settle(fixture);
    };
    const ownCards = (): number => host.querySelectorAll('app-providers-card, app-models-card, app-sync-log-card').length;
    const resting = (): string => textOf(host.querySelector('#shared-ai-resting'));

    it('hides providers, models and the log and says they rest once a model of the common settings is chosen', async () => {
      await openWith(chosen());

      expect(ownCards()).toBe(0);
      expect(resting()).toBe(RESTING);
      expect(host.querySelector('details')?.querySelector('app-providers-card') ?? null).toBeNull();
      expect(host.querySelector('app-general-settings-card')).not.toBeNull();
      expect(host.querySelector('app-connected-apps')).not.toBeNull();
    });

    it('shows the cards and says nothing about resting while the own providers are in use', async () => {
      await openWith(null);

      expect(ownCards()).toBe(3);
      expect(host.querySelector('#shared-ai-resting')).toBeNull();
      expect(host.querySelector('.own-providers')).toBeNull();
    });

    it('keeps the own cards hidden while the choice is paused, with the reason and the way back', async () => {
      await openWith(chosen('Revoked'));

      expect(ownCards()).toBe(0);
      expect(resting()).toBe(RESTING);
      expect(host.querySelector('#shared-ai-pause')).not.toBeNull();
      expect(host.querySelector('#shared-ai-view')).not.toBeNull();
      expect(host.querySelector('#shared-ai-own')).not.toBeNull();
    });

    it('keeps the cards, folded under their own heading, while connected apps get the own providers', async () => {
      await openWith(chosen(), true);

      const folded = host.querySelector('details.own-providers') as HTMLDetailsElement;
      expect(folded.open).toBe(false);
      expect(textOf(folded.querySelector('summary'))).toBe("Auditus' own providers (for connected apps)");
      expect(folded.querySelectorAll('app-providers-card, app-models-card, app-sync-log-card').length).toBe(3);
      expect(ownCards()).toBe(3);
      expect(host.querySelector('#shared-ai-resting')).toBeNull();
    });

    for (const connectedApps of [false, true]) {
      it(`inside a page of several apps says they rest only without connected apps, and shows no own cards (connected apps: ${connectedApps})`, async () => {
        await create();
        lists();
        http.expectOne('/api/llm/shared').flush({ paired: true, locked: false, connectedApps, choice: chosen() });
        fixture.componentRef.setInput('generalOnly', true);
        await settle(fixture);

        expect(ownCards()).toBe(0);
        expect(host.querySelector('.own-providers')).toBeNull();
        expect(resting()).toBe(connectedApps ? '' : RESTING);
      });
    }

    it('claims nothing while the choice loads', async () => {
      await create();
      lists();
      await settle(fixture);

      expect(ownCards()).toBe(3);
      expect(host.querySelector('#shared-ai-resting')).toBeNull();
      expect(host.querySelector('.own-providers')).toBeNull();
      http.expectOne('/api/llm/shared').flush({ paired: true, locked: false, connectedApps: false, choice: null });
    });

    it('claims nothing when the choice cannot be loaded', async () => {
      await create();
      lists();
      http.expectOne('/api/llm/shared').flush(null, { status: 500, statusText: 'Server Error' });
      await settle(fixture);

      expect(ownCards()).toBe(3);
      expect(host.querySelector('#shared-ai-resting')).toBeNull();
      expect(host.querySelector('.own-providers')).toBeNull();
    });
  });

  it('says that Auditus does not answer when the API is unreachable', async () => {
    await create();
    http.expectOne('/api/llm/providers').error(new ProgressEvent('error'));
    http.expectOne('/api/llm/models').flush([]);
    http.expectOne('/api/settings').flush(settingsOf());
    http.expectOne(SYNC_LOG).flush([]);
    answerConnectedApps();
    await settle(fixture);

    expect(textOf(host.querySelector('.load-error'))).toContain('Auditus does not answer');
  });

  describe('with the real dialogs', () => {
    const NO_CONTENT = { status: 204, statusText: 'No Content' };
    const inModal = <T extends HTMLElement>(selector: string): T => document.body.querySelector(selector) as T;
    const render = async (): Promise<void> => {
      TestBed.inject(ApplicationRef).tick();
      await settle(fixture);
      TestBed.inject(ApplicationRef).tick();
    };

    it('opens the edit dialog on the service of the page: empty key field, and a save reloads the page lists', async () => {
      await create();
      await answer();

      (host.querySelector('app-providers-card button.edit-button') as HTMLButtonElement).click();
      await render();

      expect(inModal<HTMLInputElement>('#provider-edit-key').value).toBe('');
      inModal<HTMLButtonElement>('#provider-edit-submit').click();
      await render();
      http.expectOne({ method: 'PUT', url: '/api/llm/providers/deepseek' }).flush(null, NO_CONTENT);
      http.expectOne('/api/llm/providers').flush([providerOf({ hasApiKey: false })]);
      http.expectOne('/api/llm/models').flush([modelOf({ isDefault: true })]);
      await settle(fixture);

      expect(textOf(host.querySelector('app-providers-card .key-state'))).toBe('Key: no key');
    });

    it('opens the add dialog on the service of the page: the providers are listed, and a save reloads the models', async () => {
      await create();
      await answer();

      (host.querySelector('app-models-card .add-model') as HTMLButtonElement).click();
      await render();

      expect(Array.from(inModal<HTMLSelectElement>('#model-add-provider').options).map((option) => textOf(option))).toEqual(['DeepSeek']);
      const apiId = inModal<HTMLInputElement>('#model-add-api-id');
      apiId.value = 'second';
      apiId.dispatchEvent(new Event('input', { bubbles: true }));
      const name = inModal<HTMLInputElement>('#model-add-name');
      name.value = 'Second';
      name.dispatchEvent(new Event('input', { bubbles: true }));
      await render();
      inModal<HTMLButtonElement>('#model-add-submit').click();
      await render();
      http.expectOne({ method: 'POST', url: '/api/llm/models' }).flush(null, NO_CONTENT);
      http.expectOne('/api/llm/models').flush([modelOf({ isDefault: true }), modelOf({ modelId: 'second', modelName: 'Second' })]);
      await settle(fixture);

      expect(host.querySelectorAll('app-models-card li.model-row').length).toBe(2);
    });
  });
});
