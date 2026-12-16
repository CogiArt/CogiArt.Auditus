// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { ChannelPluginSummary } from '../../../../domain/models/channel-plugins/channel-plugin-summary.interface';
import { answerChannelPluginReads, pendingPluginReads, pluginOf } from '../../../../testing/channel-plugins.testing';
import { settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { EndablePage } from '../../../../testing/endable-page.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { expectPasswordManagerOptOut, expectUsernameHint } from '../../../../testing/username-hint.testing';
import { PluginAccountDialogComponent } from './plugin-account-dialog.component';
import { PluginAccountRequest } from './plugin-account-request.type';

const CREATE_URL = '/api/plugin-accounts';
const SECRET_URL = '/api/plugin-accounts/acc-7/secret';
const LIST_URL = '/api/source-accounts';
const TOKEN = 'tok-very-secret-123';

describe('PluginAccountDialogComponent', () => {
  let fixture: ComponentFixture<PluginAccountDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };

  const open = async (request: PluginAccountRequest = { mode: 'new', plugin: pluginOf() }): Promise<void> => {
    activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [PluginAccountDialogComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: NgbActiveModal, useValue: activeModal }, new EndablePage().provider, englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(PluginAccountDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.componentInstance.configure(request);
    await settle(fixture);
  };

  afterEach(() => {
    http.match(LIST_URL).forEach((request) => request.flush([]));
    answerChannelPluginReads(http);
    http.verify({ ignoreCancelled: true });
  });

  const el = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const type = async (selector: string, value: string): Promise<void> => {
    typeInto(el<HTMLInputElement>(selector), value);
    await settle(fixture);
  };
  const submit = async (): Promise<void> => {
    el<HTMLButtonElement>('#plugin-account-submit').click();
    await settle(fixture);
  };
  const fill = async (): Promise<void> => {
    await type('#plugin-account-field-0', ' lemmy.example ');
    await type('#plugin-account-field-1', TOKEN);
  };
  const createRequest = (): TestRequest => http.expectOne({ method: 'POST', url: CREATE_URL });
  const labels = (): string[] => Array.from(host.querySelectorAll('label.form-label')).map((label) => textOf(label));

  it('builds the form from the fields of the plugin, with the labels of the plugin and the required mark', async () => {
    await open();
    expect(textOf(el('#plugin-account-title'))).toBe('Add an account through "Lemmy"');
    expect(labels()).toEqual(['Name (optional)', 'Server (required)', 'Access token (required)']);
    expect(el<HTMLInputElement>('#plugin-account-field-0').type).toBe('text');
    expect(el<HTMLInputElement>('#plugin-account-field-1').type).toBe('password');
    expect(el<HTMLInputElement>('#plugin-account-field-1').hasAttribute('maxlength')).toBe(false);
    expect(textOf(el('#plugin-account-mode'))).toContain('takes notes without AI');
  });

  it('says for every field whether the plugin sees its value', async () => {
    await open();
    expect(textOf(el('#plugin-account-field-0-visibility'))).toBe('The plugin can see this value.');
    expect(textOf(el('#plugin-account-field-1-visibility'))).toBe('The plugin never sees this value.');
    expect(el('#plugin-account-field-0-help').contains(el('#plugin-account-field-0-visibility'))).toBe(true);
  });

  it('keeps password managers away from the secret and puts one username hint before it', async () => {
    await open();
    expectPasswordManagerOptOut(host, true);
    expectUsernameHint(host, 'plugin-secret:example.lemmy:');
  });

  it('shows the help of a field as a collapsible explanation, as plain text', async () => {
    await open({ mode: 'new', plugin: pluginOf({ fields: [{ key: 'token', type: 'secret', label: 'Token', help: '<b>Help</b>', required: true, maxLength: null }] }) });
    expect(el('#plugin-account-field-0-help app-explanation')).not.toBeNull();
    expect(host.querySelector('b')).toBeNull();
  });

  it('names a missing required field and sends nothing', async () => {
    await open();
    await type('#plugin-account-field-0', 'lemmy.example');
    await submit();
    expect(textOf(el('#plugin-account-error'))).toBe('Fill in "Access token".');
  });

  it('never cuts a value that is too long: it names the limit and sends nothing', async () => {
    await open();
    await type('#plugin-account-field-0', 'lemmy.example');
    await type('#plugin-account-field-1', 'x'.repeat(201));
    await submit();
    expect(textOf(el('#plugin-account-error'))).toContain('"Access token" is too long: at most 200 characters.');
    expect(el('#plugin-account-field-1').getAttribute('aria-invalid')).toBe('true');
    expect(el<HTMLInputElement>('#plugin-account-field-1').value).toBe('');
    http.expectNone({ method: 'POST', url: CREATE_URL });
  });

  it('reads field keys such as constructor and valueOf only as own values', async () => {
    const field = (key: string, required: boolean) => ({ key, type: 'text' as const, label: key, help: null, required, maxLength: null });
    await open({ mode: 'new', plugin: pluginOf({ fields: [field('constructor', true), field('valueOf', false)] }) });
    expect(el<HTMLInputElement>('#plugin-account-field-0').value).toBe('');
    await submit();
    expect(textOf(el('#plugin-account-error'))).toBe('Fill in "constructor".');
    await type('#plugin-account-field-0', ' anna ');
    await submit();
    expect(createRequest().request.body).toEqual({ pluginId: 'example.lemmy', values: { constructor: 'anna', valueOf: '' } });
  });

  it('sends the trimmed values with the plugin id, reads the lists again and closes with the name', async () => {
    await open();
    await type('#plugin-account-name', 'My Lemmy');
    await fill();
    await submit();
    const request = createRequest();
    expect(request.request.body).toEqual({ pluginId: 'example.lemmy', displayName: 'My Lemmy', values: { server: 'lemmy.example', token: TOKEN } });
    expect(el<HTMLInputElement>('#plugin-account-field-1').value).toBe('');
    expect(textOf(el('#plugin-account-status'))).toContain('checking the access');
    request.flush({ id: 'acc-1', displayName: 'anna@lemmy.example' }, { status: 201, statusText: 'Created' });
    await settle(fixture);
    expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'acc-1', displayName: 'My Lemmy', renewed: false });
    expect(http.match(LIST_URL)).toHaveLength(1);
    expect(pendingPluginReads(http)).toHaveLength(1);
  });

  it('names the field the API refused by its label', async () => {
    await open();
    await fill();
    await submit();
    createRequest().flush({ field: 'server' }, { status: 400, statusText: 'Bad Request' });
    await settle(fixture);
    expect(textOf(el('#plugin-account-error'))).toBe('Distill did not accept the value of "Server". Check it.');
    expect(el('#plugin-account-field-0').getAttribute('aria-invalid')).toBe('true');
  });

  it.each([
    [424, 'The channel refused the access'],
    [409, 'already connected'],
    [429, 'slowing down requests'],
    [502, 'could not reach the channel'],
  ])('names the refusal for status %i', async (status, text) => {
    await open();
    await fill();
    await submit();
    createRequest().flush({}, { status, statusText: 'Refused' });
    await settle(fixture);
    expect(textOf(el('#plugin-account-error'))).toContain(text);
    expect(activeModal.close).not.toHaveBeenCalled();
  });

  it('replaces only the secrets of an account through its secret route', async () => {
    const plugin: ChannelPluginSummary = pluginOf();
    await open({ mode: 'renew', plugin, accountId: 'acc-7', displayName: 'My Lemmy' });
    expect(textOf(el('#plugin-account-title'))).toBe('Replace the access of "My Lemmy"');
    expect(labels()).toEqual(['Access token (required)']);
    expect(el('#plugin-account-name')).toBeNull();
    expectUsernameHint(host, 'plugin-secret:example.lemmy:My Lemmy');
    await type('#plugin-account-field-0', TOKEN);
    await submit();
    const request = http.expectOne({ method: 'PUT', url: SECRET_URL });
    expect(request.request.body).toEqual({ values: { token: TOKEN } });
    request.flush(null, { status: 204, statusText: 'No Content' });
    await settle(fixture);
    expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'acc-7', displayName: 'My Lemmy', renewed: true });
  });

  it('says for a 404 on replacing a secret that the account or its plugin is no longer available', async () => {
    await open({ mode: 'renew', plugin: pluginOf(), accountId: 'acc-7', displayName: 'anna@lemmy.example' });
    await type('#plugin-account-field-0', TOKEN);
    await submit();
    http.expectOne({ method: 'PUT', url: SECRET_URL }).flush(null, { status: 404, statusText: 'Not Found' });
    await settle(fixture);
    expect(textOf(el('#plugin-account-error'))).toBe(
      'This account or its plugin is no longer available (removed or switched off). Close the dialog and look at the list again.',
    );
  });

  it('says that a replaced secret of another user of the channel is refused (422)', async () => {
    await open({ mode: 'renew', plugin: pluginOf(), accountId: 'acc-7', displayName: 'My Lemmy' });
    await type('#plugin-account-field-0', TOKEN);
    await submit();
    http.expectOne({ method: 'PUT', url: SECRET_URL }).flush(null, { status: 422, statusText: 'Unprocessable Entity' });
    await settle(fixture);
    expect(textOf(el('#plugin-account-error'))).toContain('belongs to another account at the channel');
    expect(activeModal.close).not.toHaveBeenCalled();
  });

  it('says that the plugin asks for an unknown kind of input and offers no submit', async () => {
    await open({ mode: 'new', plugin: pluginOf({ fields: [{ key: 'x', type: 'colour' as 'text', label: 'X', help: null, required: false, maxLength: null }] }) });
    expect(el('#plugin-account-unsupported')).not.toBeNull();
    expect(el<HTMLButtonElement>('#plugin-account-submit').disabled).toBe(true);
  });
});
