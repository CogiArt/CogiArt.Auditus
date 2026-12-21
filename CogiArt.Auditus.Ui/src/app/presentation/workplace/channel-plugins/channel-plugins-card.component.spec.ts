// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { ChannelPluginSummary } from '../../../domain/models/channel-plugins/channel-plugin-summary.interface';
import { answerChannelPluginReads, pendingPluginReads, pluginOf } from '../../../testing/channel-plugins.testing';
import { settle, textOf } from '../../../testing/dom.testing';
import { inModal, noAnimationProvider, renderAll } from '../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ToastService } from '../../toast/toast.service';
import { ChannelPluginsCardComponent } from './channel-plugins-card.component';

const PLUGIN_URL = '/api/channel-plugins/example.lemmy';

describe('ChannelPluginsCardComponent', () => {
  let fixture: ComponentFixture<ChannelPluginsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const open = async (plugins: readonly ChannelPluginSummary[] = [pluginOf()]): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [ChannelPluginsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), englishTranslation(), noAnimationProvider],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ChannelPluginsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    await settle(fixture);
    const reads = pendingPluginReads(http);
    expect(reads).toHaveLength(1);
    expect(reads[0].request.params.get('language')).toBe('en');
    reads[0].flush(plugins);
    await settle(fixture);
  };

  afterEach(() => {
    TestBed.inject(NgbModal).dismissAll();
    answerChannelPluginReads(http);
    http.verify({ ignoreCancelled: true });
  });

  const el = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.plugin-row'));
  const message = (): string => textOf(el('#channel-plugins-message'));
  const toastTexts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl as string);
  const click = async (element: HTMLElement): Promise<void> => {
    element.click();
    await renderAll(fixture);
  };

  it('has a heading, an install icon command with an accessible name and a hidden ZIP file input', async () => {
    await open();
    expect(textOf(el('#channel-plugins-title'))).toBe('Channel plugins');
    const install = el<HTMLButtonElement>('#channel-plugins-install');
    expect(install.getAttribute('aria-label')).toBe('Install or update a plugin (choose a ZIP file)');
    expect(textOf(install)).toBe('');
    const input = el<HTMLInputElement>('#channel-plugins-file');
    expect(input.hidden).toBe(true);
    expect(input.accept).toBe('.zip,application/zip');
  });

  it('says that no plugin is installed yet', async () => {
    await open([]);
    expect(el('#channel-plugins-empty')).not.toBeNull();
  });

  it('shows name, version, author, signature, account count, state and the homepage as a safe link per plugin', async () => {
    await open([pluginOf({ accounts: 2 }), pluginOf({ id: 'other.one', name: 'Other', signed: false, enabled: false, homepage: 'http://insecure.example' })]);
    const [first, second] = rows();
    expect(textOf(first)).toContain('Lemmy');
    expect(textOf(first)).toContain('Version 1.2.0');
    expect(textOf(first)).toContain('By Example Publisher');
    expect(first.querySelector('.plugin-signed')).not.toBeNull();
    expect(textOf(first.querySelector('.plugin-accounts'))).toBe('Accounts: 2');
    expect(textOf(first.querySelector('.plugin-state'))).toBe('Switched on');
    const link = first.querySelector('a.plugin-homepage') as HTMLAnchorElement;
    expect(link.getAttribute('href')).toBe('https://example.org/lemmy');
    expect(link.getAttribute('rel')).toBe('noopener noreferrer');
    expect(second.querySelector('.plugin-unsigned')).not.toBeNull();
    expect(textOf(second.querySelector('.plugin-state'))).toContain('Switched off');
    expect(second.querySelector('a.plugin-homepage')).toBeNull();
  });

  it('has only icon commands in a row, each with an accessible name and no text', async () => {
    await open();
    const buttons = Array.from(rows()[0].querySelectorAll('button'));
    expect(buttons.map((button) => button.getAttribute('aria-label'))).toEqual(['Switch "Lemmy" off', 'Update "Lemmy" (choose a ZIP file)', 'Remove "Lemmy"']);
    buttons.forEach((button) => expect(textOf(button)).toBe(''));
  });

  it('switches a plugin off, says so and reads the list again', async () => {
    await open();
    await click(rows()[0].querySelector('button.plugin-toggle') as HTMLElement);
    const request: TestRequest = http.expectOne({ method: 'PUT', url: `${PLUGIN_URL}/enabled` });
    expect(request.request.body).toEqual({ enabled: false });
    request.flush(null, { status: 204, statusText: 'No Content' });
    await settle(fixture);
    expect(toastTexts()).toContain('"Lemmy" is switched off. Auditus no longer reads its accounts.');
    expect(pendingPluginReads(http)).toHaveLength(1);
  });

  it('does not delete a plugin that accounts still use: it names the count and sends no request', async () => {
    await open([pluginOf({ accounts: 3 })]);
    await click(rows()[0].querySelector('button.plugin-remove') as HTMLElement);
    expect(message()).toContain('"Lemmy" is still used by 3 accounts and stays installed');
    expect(inModal('#confirm-dialog-title')).toBeNull();
    http.expectNone({ method: 'DELETE', url: PLUGIN_URL });
  });

  it('asks first and removes a plugin without accounts', async () => {
    await open();
    await click(rows()[0].querySelector('button.plugin-remove') as HTMLElement);
    expect(textOf(inModal('#confirm-dialog-title'))).toBe('Remove the plugin?');
    await click(inModal<HTMLButtonElement>('.modal-footer .btn-danger'));
    http.expectOne({ method: 'DELETE', url: PLUGIN_URL }).flush(null, { status: 204, statusText: 'No Content' });
    await settle(fixture);
    expect(toastTexts()).toContain('"Lemmy" is removed.');
  });

  it('names the account count of the API when the delete is refused with 409', async () => {
    await open();
    await click(rows()[0].querySelector('button.plugin-remove') as HTMLElement);
    await click(inModal<HTMLButtonElement>('.modal-footer .btn-danger'));
    http.expectOne({ method: 'DELETE', url: PLUGIN_URL }).flush({ reason: 'inUse', accounts: 4 }, { status: 409, statusText: 'Conflict' });
    await settle(fixture);
    expect(message()).toContain('still used by 4 accounts');
  });

  it('shows plugin texts as plain text, never as markup', async () => {
    await open([pluginOf({ name: '<img src=x>', description: '<script>bad()</script>' })]);
    expect(host.querySelector('img')).toBeNull();
    expect(host.querySelector('script')).toBeNull();
    expect(textOf(rows()[0].querySelector('.plugin-name'))).toBe('<img src=x>');
  });
});
