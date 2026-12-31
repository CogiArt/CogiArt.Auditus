// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { importProvidersFrom } from '@angular/core';
import { mergeCatalogues, provideCogiArtCommon } from '@cogiart/common/core';
import libraryEnglish from '@cogiart/common/mcp/i18n/en.json';
import { KC_MCP_PUBLIC_BASE_URL, KcMcpTokenCardComponent, McpToken } from '@cogiart/common/mcp';
import { TranslateLoader, TranslateModule } from '@ngx-translate/core';
import { of } from 'rxjs';
import auditusEnglish from '../../../../assets/i18n/en.json';
import { AUDITUS_COGIART_COMMON_CONFIG } from '../../../cogiart-common.config';
import { MCP_PUBLIC_BASE_URL } from '../../../domain/constants/mcp.constants';
import { McpSettings } from '../../../domain/models/mcp/mcp-settings.interface';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { kcMcpSettingsOf, mcpSettingsOf, mcpTokenOf } from '../../../testing/mcp.testing';
import { useEnglish } from '../../../testing/translation.testing';
import { ToastService } from '../../toast/toast.service';
import { McpSettingsCardComponent } from './mcp-settings-card.component';

const SETTINGS_URL = '/api/mcp-access';
const TOKEN_SETTINGS_URL = '/api/mcp/settings';
const TOKENS_URL = '/api/mcp/tokens';
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const AUDITUS = 'Auditus';
const MERGED_ENGLISH = mergeCatalogues([libraryEnglish], auditusEnglish, AUDITUS);

describe('McpSettingsCardComponent', () => {
  let fixture: ComponentFixture<McpSettingsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (settings: McpSettings | null = mcpSettingsOf(), tokens: readonly McpToken[] = [mcpTokenOf()]): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [McpSettingsCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideCogiArtCommon(AUDITUS_COGIART_COMMON_CONFIG),
        importProvidersFrom(
          TranslateModule.forRoot({ loader: { provide: TranslateLoader, useValue: { getTranslation: () => of(MERGED_ENGLISH) } } }),
        ),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(McpSettingsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    answerSwitch(settings);
    await settle(fixture);
    if (settings?.internetMode !== true || settings.sameMachineOnly) answerTokenCard(tokens);
    await fixture.whenStable();
    await settle(fixture);
  };

  const answerSwitch = (settings: McpSettings | null): void => {
    const request = http.expectOne({ method: 'GET', url: SETTINGS_URL });
    if (settings === null) request.flush(null, { status: 500, statusText: 'Server Error' });
    else request.flush(settings);
  };

  const answerTokenCard = (tokens: readonly McpToken[]): void => {
    http.expectOne({ method: 'GET', url: TOKEN_SETTINGS_URL }).flush(kcMcpSettingsOf());
    http.expectOne({ method: 'GET', url: TOKENS_URL }).flush(tokens);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const toastTexts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl);
  const put = (): TestRequest => http.expectOne({ method: 'PUT', url: SETTINGS_URL });

  afterEach(() => {
    try {
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
      vi.restoreAllMocks();
    }
  });

  describe('the card', () => {
    it('stacks the switch, the token card of the library and the instructions, like Dictor', async () => {
      await create();

      expect(textOf(host.querySelector('h3#mcp-title'))).toBe('External AI tools (MCP)');
      const tiles = Array.from(host.querySelectorAll(':scope > .mcp-tile'));
      expect(tiles.map((tile) => tile.tagName.toLowerCase())).toEqual(['section', 'kc-mcp-token-card', 'div']);
      expect(host.querySelector('app-mcp-connect-instructions')).not.toBeNull();
      expect(textOf(field('mcp-connect-address'))).toBe('http://127.0.0.1:5080/mcp');
    });

    it("gives the library's token card the fixed local address tools connect to, not the page's origin", async () => {
      await create();

      const card = fixture.debugElement.query(By.directive(KcMcpTokenCardComponent));
      expect(card.injector.get(KC_MCP_PUBLIC_BASE_URL)).toBe(MCP_PUBLIC_BASE_URL);
      expect(MCP_PUBLIC_BASE_URL).not.toBe(window.location.origin);
    });

    it("words the library card's texts for Auditus: what a tool can do, who receives the data and what it sees", async () => {
      await create();

      expect(textOf(field('kc-mcp-intro'))).toContain('They only read: they cannot change, send or delete anything.');
      expect(textOf(field('kc-mcp-privacy'))).toContain('The answers go to the provider of the tool you connect');
      expect(textOf(field('kc-mcp-privacy'))).toContain('only as placeholders such as NAME-0001');
      expect(textOf(field('kc-mcp-privacy'))).toContain('“Only notify”');
    });

    it('shows a load error of the switch with an icon command to load again', async () => {
      await create(null);

      expect(textOf(field('mcp-settings-load-error'))).toContain('That did not work. Please try again.');
      field('mcp-settings-reload').click();
      await settle(fixture);
      answerSwitch(mcpSettingsOf());
      await settle(fixture);

      expect(field('mcp-settings-load-error')).toBeNull();
    });
  });

  describe('the switch', () => {
    it('is off by default and says what off means', async () => {
      await create();

      expect(field<HTMLInputElement>('mcp-enabled').checked).toBe(false);
      expect(field<HTMLInputElement>('mcp-enabled').getAttribute('role')).toBe('switch');
      expect(textOf(field('mcp-enabled-hint'))).toContain('Off by default.');
      expect(textOf(field('mcp-enabled-hint'))).toContain('Switching it off does not revoke the access keys.');
    });

    it('switches on with a PUT, reloads the state and says it is saved', async () => {
      await create();

      field<HTMLInputElement>('mcp-enabled').click();
      await settle(fixture);
      const request = put();
      expect(request.request.body).toEqual({ enabled: true });
      request.flush(null, NO_CONTENT);
      await settle(fixture);
      http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(mcpSettingsOf({ enabled: true }));
      await settle(fixture);

      expect(field<HTMLInputElement>('mcp-enabled').checked).toBe(true);
      expect(toastTexts()).toEqual(['Saved.']);
    });

    it('switches off with a PUT of enabled false', async () => {
      await create(mcpSettingsOf({ enabled: true }));

      field<HTMLInputElement>('mcp-enabled').click();
      await settle(fixture);

      expect(put().request.body).toEqual({ enabled: false });
    });

    it('takes the switch back and says why when the API refuses', async () => {
      await create();

      field<HTMLInputElement>('mcp-enabled').click();
      await settle(fixture);
      put().flush({ result: 'DisabledByConfiguration' }, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(field<HTMLInputElement>('mcp-enabled').checked).toBe(false);
      expect(textOf(field('mcp-error'))).toBe('The configuration of this installation forbids external AI tools.');
      expect(toastTexts()).toEqual([]);
    });

    it('is disabled, with the reason, when the configuration of the installation forbids the access', async () => {
      await create(mcpSettingsOf({ allowedByConfiguration: false }));

      expect(field<HTMLInputElement>('mcp-enabled').disabled).toBe(true);
      expect(textOf(field('mcp-forbidden'))).toBe('The configuration of this installation forbids external AI tools.');
    });

    it('is disabled in the internet mode, which says the access follows later, also under the address', async () => {
      await create(mcpSettingsOf({ internetMode: true }));

      expect(field<HTMLInputElement>('mcp-enabled').disabled).toBe(true);
      expect(field('mcp-forbidden')).toBeNull();
      expect(textOf(field('mcp-internet-mode'))).toBe(
        'External AI tools are not available in the internet mode yet. Access over the internet follows later.',
      );
      expect(textOf(field('mcp-connect-internet-later'))).toContain('Access for AI tools over the internet follows later');
    });

    it('works in the internet mode with the access for programs on the same server, with its note and the public address', async () => {
      await create(mcpSettingsOf({ internetMode: true, sameMachineOnly: true }));

      expect(field<HTMLInputElement>('mcp-enabled').disabled).toBe(false);
      expect(field('mcp-internet-mode')).toBeNull();
      expect(textOf(field('mcp-same-machine'))).toContain('only programs on the same server');
      expect(textOf(field('mcp-connect-same-machine'))).toContain(`${location.origin}/mcp`);
      expect(field('mcp-connect-internet-later')).toBeNull();
      expect(field('mcp-tokens')).not.toBeNull();
      expect(fixture.debugElement.query(By.directive(KcMcpTokenCardComponent)).injector.get(KC_MCP_PUBLIC_BASE_URL)).toBe(location.origin);
    });

    it('shows no internet note in the local mode', async () => {
      await create(mcpSettingsOf());

      expect(field('mcp-internet-mode')).toBeNull();
      expect(field('mcp-connect-internet-later')).toBeNull();
    });
  });

  describe('the token card', () => {
    it('names the two scopes of Auditus, placeholders first and as the default', async () => {
      await create();

      const options = Array.from(field<HTMLSelectElement>('kc-mcp-scope').options);
      expect(options.map((option) => [option.value, textOf(option)])).toEqual([
        ['masked', 'Placeholders (recommended)'],
        ['unmasked', 'Real data'],
      ]);
      expect(field<HTMLSelectElement>('kc-mcp-scope').value).toBe('masked');
      expect(field('kc-mcp-confirm-scope')).toBeNull();
    });

    it('asks for the confirmation of real data and sends it with the create, never without it', async () => {
      await create();

      typeInto(field<HTMLInputElement>('kc-mcp-label'), 'Open tool');
      const select = field<HTMLSelectElement>('kc-mcp-scope');
      select.value = 'unmasked';
      select.dispatchEvent(new Event('change'));
      await settle(fixture);

      expect(textOf(field('kc-mcp-confirm-scope-warning'))).toContain('this tool sees real names, addresses and phone numbers');
      field('kc-mcp-create-button').click();
      await settle(fixture);
      http.expectNone({ method: 'POST', url: TOKENS_URL });

      field<HTMLInputElement>('kc-mcp-confirm-scope-check').click();
      await settle(fixture);
      field('kc-mcp-create-button').click();
      await settle(fixture);
      const request = http.expectOne({ method: 'POST', url: TOKENS_URL });
      expect(request.request.body).toEqual({ label: 'Open tool', scope: 'unmasked', confirmed: true });
    });

    it('marks a token that sees real data and shows the calls of the last 30 days', async () => {
      await create(mcpSettingsOf(), [mcpTokenOf({ id: 'token-3', label: 'Open tool', scope: 'unmasked', callCount: 7 })]);

      const row = host.querySelector('.token-row') as HTMLElement;
      expect(row.querySelector('.token-scope-warning')).not.toBeNull();
      expect(textOf(row)).toContain('Real data');
      expect(textOf(row.querySelector('.token-calls'))).toContain('7');
      expect(textOf(row.querySelector('.token-calls'))).toContain('30');
    });

    it('is left out in the internet mode, where the access waits for its own sign-in', async () => {
      await create(mcpSettingsOf({ internetMode: true }));

      expect(host.querySelector('kc-mcp-token-card')).toBeNull();
      http.expectNone({ method: 'GET', url: TOKENS_URL });
    });
  });
});
