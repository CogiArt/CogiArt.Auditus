// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { ChannelPluginSummary } from '../../../domain/models/channel-plugins/channel-plugin-summary.interface';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { answerChannelPluginReads, pendingPluginReads, pluginOf } from '../../../testing/channel-plugins.testing';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { answerLinkedDeviceReads } from '../../../testing/linked-devices.testing';
import { inModal, modalAccessibleName, noAnimationProvider, renderAll } from '../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ToastService } from '../../toast/toast.service';
import { AccountsCardComponent } from './accounts-card.component';
import { ChannelPluginsStoreService } from '../../../application/channel-plugins/channel-plugins-store.service';

const LIST = '/api/source-accounts';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

const pluginAccount = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary => ({
  id: 'p-1',
  displayName: 'My Lemmy',
  host: 'lemmy.example',
  userName: 'anna',
  folder: '',
  isEnabled: true,
  lastSyncUtc: '2026-12-15T09:00:00Z',
  lastError: null,
  authKind: 'PluginCredential',
  needsSignIn: false,
  kind: 'Plugin',
  processingMode: 'NotifyOnly',
  aiAllowed: true,
  notifyPreviewEnabled: true,
  includeBotMessages: false,
  pluginId: 'example.lemmy',
  pluginName: 'Lemmy',
  ...overrides,
});

describe('AccountsCardComponent: channel plugin accounts', () => {
  let fixture: ComponentFixture<AccountsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const open = async (accounts: readonly SourceAccountSummary[], plugins: readonly ChannelPluginSummary[] = [pluginOf({ accounts: 1 })]): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [AccountsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), englishTranslation(), noAnimationProvider],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AccountsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: LIST }).flush(accounts);
    answerChannelPluginReads(http, plugins);
    await settle(fixture);
  };

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      http.match({ method: 'GET', url: LIST }).filter((request) => !request.cancelled).forEach((request) => request.flush([]));
      answerLinkedDeviceReads(http);
      answerChannelPluginReads(http);
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.mailbox-row'));
  const signIn = (row: HTMLElement): HTMLElement => row.querySelector('.sign-in') as HTMLElement;
  const state = (row: HTMLElement): HTMLElement => row.querySelector('.state-cell') as HTMLElement;
  const button = (row: HTMLElement, cssClass: string): HTMLButtonElement | null => row.querySelector(`button.${cssClass}`);
  const actions = (row: HTMLElement): string[] =>
    Array.from(row.querySelectorAll<HTMLButtonElement>('.actions button')).map((element) => Array.from(element.classList).find((name) => name.endsWith('-button')) ?? '');

  it('names the plugin as the kind, with the server and the mode without AI, and the plug icon', async () => {
    await open([pluginAccount()]);
    const row = rows()[0];
    expect(textOf(signIn(row))).toMatch(/^Plugin "Lemmy"/);
    expect(textOf(signIn(row).querySelector('small.plugin-server'))).toBe('Server: lemmy.example');
    expect(textOf(signIn(row).querySelector('small.mode'))).toBe('Mode: notify only, without AI');
    expect(row.querySelector('[data-icon="plugin-plug"]')).not.toBeNull();
  });

  it('names a plugin account plainly when the API gives no plugin name', async () => {
    await open([pluginAccount({ pluginName: null })]);
    expect(textOf(signIn(rows()[0]))).toMatch(/^Channel plugin/);
  });

  it('shows the plugin name as plain text, never as markup', async () => {
    await open([pluginAccount({ pluginName: '<img src=x>' })]);
    expect(rows()[0].querySelector('img')).toBeNull();
    expect(textOf(signIn(rows()[0]))).toContain('Plugin "<img src=x>"');
  });

  it('offers the connection test, the key icon, exactly one mode command, the appearance and delete', async () => {
    await open([pluginAccount()]);
    expect(actions(rows()[0])).toEqual(['test-button', 'plugin-secret-button', 'mode-button', 'appearance-button', 'delete-button']);
    const renew = button(rows()[0], 'plugin-secret-button') as HTMLButtonElement;
    expect(renew.getAttribute('aria-label')).toBe('Replace the access of "My Lemmy"');
    expect(textOf(renew)).toBe('');
  });

  it('offers no key icon when the plugin has no secret field', async () => {
    await open([pluginAccount()], [pluginOf({ fields: [{ key: 'server', type: 'host', label: 'Server', help: null, required: true, maxLength: null }] })]);
    expect(actions(rows()[0])).toEqual(['test-button', 'mode-button', 'appearance-button', 'delete-button']);
  });

  it('keeps the highlighted key icon for an account that needs a new access, even when the plugin list is empty', async () => {
    await open([pluginAccount({ needsSignIn: true, lastError: 'SignInRequired' })], []);
    expect(textOf(state(rows()[0]))).toContain('New access needed');
    expect(button(rows()[0], 'plugin-secret-button')?.classList.contains('tone-attention')).toBe(true);
  });

  it.each([
    ['PluginMissing', 'removed or is switched off'],
    ['PluginFailed', 'the plugin stopped with an error'],
    ['PluginUnavailable', 'the channel could not be read'],
    ['PluginRateLimited', 'the channel slowed Distill down'],
    ['PluginTimeLimit', 'reading this account took too long'],
  ])('says what %s means', async (lastError, text) => {
    await open([pluginAccount({ lastError })]);
    expect(textOf(state(rows()[0]))).toContain(text);
    if (lastError !== 'PluginMissing') expect(textOf(state(rows()[0]))).toContain('Distill stored nothing from that pass');
    expect(textOf(state(rows()[0]))).not.toContain('kept what');
  });

  it.each([
    [{ ok: true, kind: 'Connected', messageCount: 3 }, 'Connected. The plugin checked the access'],
    [{ ok: false, kind: 'PluginMissing', messageCount: null }, 'removed or is switched off'],
    [{ ok: false, kind: 'PluginFailed', messageCount: null }, 'stopped with an error during the check'],
    [{ ok: false, kind: 'PluginUnavailable', messageCount: null }, 'could not be reached by the plugin'],
    [{ ok: false, kind: 'PluginRateLimited', messageCount: null }, 'slowing down requests'],
    [{ ok: false, kind: 'PluginTimeLimit', messageCount: null }, 'took too long for the check'],
  ])('says the result of the connection test in plugin words', async (answer, text) => {
    await open([pluginAccount()]);
    button(rows()[0], 'test-button')?.click();
    await settle(fixture);
    http.expectOne({ method: 'POST', url: '/api/source-accounts/p-1/test' }).flush(answer);
    http.match({ method: 'GET', url: LIST }).forEach((request) => request.flush([pluginAccount()]));
    await settle(fixture);
    expect(textOf(rows()[0].querySelector('[role="status"]'))).toContain(text);
  });

  it('asks for the plugin AI warning and its confirmation before the AI can be switched on, like Telegram', async () => {
    await open([pluginAccount()]);
    button(rows()[0], 'mode-button')?.click();
    await renderAll(fixture);
    inModal<HTMLInputElement>('#processing-mode-distill').click();
    await renderAll(fixture);
    const warning = inModal('#processing-mode-telegram-warning');
    expect(textOf(warning)).toContain('This account is read by a plugin, that is by foreign code.');
    expect(warning.getAttribute('role')).toBe('note');
    expect(inModal<HTMLInputElement>('#processing-mode-telegram-confirm').checked).toBe(false);
  });

  it('replaces the secret through the plugin account dialog and tests the connection afterwards', async () => {
    await open([pluginAccount()]);
    button(rows()[0], 'plugin-secret-button')?.click();
    await renderAll(fixture);
    expect(modalAccessibleName()).toBe('Replace the access of "My Lemmy"');
    typeInto(inModal<HTMLInputElement>('#plugin-account-field-0'), 'tok-new');
    await renderAll(fixture);
    inModal<HTMLButtonElement>('#plugin-account-submit').click();
    await renderAll(fixture);
    http.expectOne({ method: 'PUT', url: '/api/plugin-accounts/p-1/secret' }).flush(null, NO_CONTENT);
    await renderAll(fixture);
    http.expectOne({ method: 'POST', url: '/api/source-accounts/p-1/test' }).flush({ ok: true, kind: 'Connected', messageCount: 0 });
    http.match({ method: 'GET', url: LIST }).forEach((request) => request.flush([pluginAccount()]));
    await renderAll(fixture);
    expect(textOf(rows()[0].querySelector('[role="status"]'))).toContain('Connected. The plugin checked the access');
  });

  it('offers every enabled plugin in the kind dialog and opens its account dialog', async () => {
    await open([]);
    (host.querySelector('.card-head button.add-mailbox') as HTMLButtonElement).click();
    await renderAll(fixture);
    answerChannelPluginReads(http, [pluginOf(), pluginOf({ id: 'off.one', name: 'Off', enabled: false })]);
    await renderAll(fixture);
    const choices = Array.from(document.body.querySelectorAll<HTMLButtonElement>('button[id^="account-kind-plugin-"]'));
    expect(choices.map((choice) => textOf(choice))).toEqual([expect.stringContaining('Lemmy')]);
    choices[0].click();
    await renderAll(fixture);
    expect(modalAccessibleName()).toBe('Add an account through "Lemmy"');
  });

  it('says that the plugin is missing instead of opening a dialog when it is no longer installed', async () => {
    await open([pluginAccount({ needsSignIn: true })], []);
    button(rows()[0], 'plugin-secret-button')?.click();
    await renderAll(fixture);
    expect(TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl)).toContain(
      'This plugin is no longer installed or is switched off. Switch it on in the card "Channel plugins".',
    );
    expect(pendingPluginReads(http)).toHaveLength(0);
  });

  it('reads the accounts again after a plugin change in this tab, so a cleared plugin error disappears at once', async () => {
    await open([pluginAccount({ lastError: 'PluginMissing' })]);
    expect(textOf(state(rows()[0]))).toContain('removed or is switched off');
    TestBed.inject(ChannelPluginsStoreService).changed();
    await settle(fixture);
    http.expectOne({ method: 'GET', url: LIST }).flush([pluginAccount({ lastError: null })]);
    await settle(fixture);
    expect(textOf(state(rows()[0]))).not.toContain('removed or is switched off');
  });
});
