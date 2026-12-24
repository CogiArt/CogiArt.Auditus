// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpInterceptorFn, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { Provider } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { of } from 'rxjs';
import { FRESH_SIGN_IN_HEADER, FRESH_SIGN_IN_REQUIRED } from '../../../../domain/constants/fresh-sign-in.constants';
import { ChannelPluginPreview } from '../../../../domain/models/channel-plugins/channel-plugin-preview.interface';
import { answerChannelPluginReads, pluginOf, textOfBlob, zipFileOf, zipTextFileOf } from '../../../../testing/channel-plugins.testing';
import { settle, textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { freshSignInInterceptor } from '../../../shared/step-up-dialog/fresh-sign-in.interceptor';
import { StepUpDialogService } from '../../../shared/step-up-dialog/step-up-dialog.service';
import { PluginInstallDialogComponent } from './plugin-install-dialog.component';
import { pressEnter } from '@cogiart/common/core/refuse-held-key/press-keys.testing';

const PREVIEW_URL = '/api/channel-plugins/preview';
const INSTALL_URL = '/api/channel-plugins';
const ZIP_TEXT = 'PK-fake-zip-bytes';
const SHA = 'a'.repeat(64);

const previewOf = (change: Partial<ChannelPluginPreview> = {}): ChannelPluginPreview => {
  const plugin = pluginOf();
  return {
    id: plugin.id,
    version: plugin.version,
    name: plugin.name,
    description: plugin.description,
    author: plugin.author,
    homepage: plugin.homepage,
    signed: plugin.signed,
    sha256: SHA,
    installedVersion: null,
    access: plugin.access,
    newAccess: null,
    installedSha256: null,
    isDowngrade: false,
    ...change,
  };
};

describe('PluginInstallDialogComponent', () => {
  let fixture: ComponentFixture<PluginInstallDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };

  const open = async (
    file: Blob = zipTextFileOf(ZIP_TEXT),
    interceptors: HttpInterceptorFn[] = [],
    extraProviders: Provider[] = [],
  ): Promise<void> => {
    activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [PluginInstallDialogComponent],
      providers: [
        provideHttpClient(withInterceptors(interceptors)),
        provideHttpClientTesting(),
        { provide: NgbActiveModal, useValue: activeModal },
        englishTranslation(),
        ...extraProviders,
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(PluginInstallDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.componentInstance.configure(file);
    await settle(fixture);
    await settle(fixture);
  };

  afterEach(() => {
    answerChannelPluginReads(http);
    http.verify({ ignoreCancelled: true });
  });

  const el = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const previewRequest = (): TestRequest => http.expectOne((request) => request.method === 'POST' && request.url === PREVIEW_URL);
  const showPreview = async (preview: ChannelPluginPreview = previewOf()): Promise<void> => {
    await open();
    previewRequest().flush(preview);
    await settle(fixture);
  };
  const refuse = async (body: object, status = 400): Promise<void> => {
    await open();
    previewRequest().flush(body, { status, statusText: 'Refused' });
    await settle(fixture);
  };

  it('sends the raw ZIP bytes for the preview in the UI language and stores nothing yet', async () => {
    await open();
    const request = previewRequest();
    expect(request.request.headers.get('Content-Type')).toBe('application/zip');
    expect(request.request.params.get('language')).toBe('en');
    expect(await textOfBlob(request.request.body as Blob)).toBe(ZIP_TEXT);
    expect(textOf(el('#plugin-install-status'))).toContain('Nothing is stored yet');
    expect(el('#plugin-install-confirm')).toBeNull();
    request.flush(previewOf());
  });

  it('names the plugin, its version, author and signature, and links its homepage only over https with noopener noreferrer', async () => {
    await showPreview();
    expect(textOf(el('#plugin-install-name'))).toBe('Lemmy');
    expect(textOf(host)).toContain('Version 1.2.0');
    expect(textOf(host)).toContain('By Example Publisher');
    expect(el('#plugin-install-signed')).not.toBeNull();
    const link = el<HTMLAnchorElement>('a.homepage');
    expect(link.getAttribute('href')).toBe('https://example.org/lemmy');
    expect(link.getAttribute('rel')).toBe('noopener noreferrer');
    expect(link.getAttribute('target')).toBe('_blank');
  });

  it('shows no link for a homepage that is not https', async () => {
    await showPreview(previewOf({ homepage: 'javascript:alert(1)' }));
    expect(el('a.homepage')).toBeNull();
  });

  it('warns about an unknown publisher when the package is not signed', async () => {
    await showPreview(previewOf({ signed: false }));
    expect(el('#plugin-install-signed')).toBeNull();
    expect(textOf(el('#plugin-install-unsigned'))).toContain('This code will read the messages of this channel');
  });

  it('keeps the warning next to the hosts visible, outside the collapsible explanation, and lists fixed hosts before the entered server', async () => {
    await showPreview(previewOf({ access: { hosts: ['{server}', 'b.example.org', 'a.example.org'], routes: [] } }));
    const warning = el('#plugin-install-hosts-warning');
    expect(textOf(warning)).toContain('could pass on what it reads to these addresses');
    expect(warning.closest('app-explanation')).toBeNull();
    const hosts = Array.from(el('#plugin-install-hosts').querySelectorAll('li')).map((item) => textOf(item));
    expect(hosts).toEqual(['a.example.org', 'b.example.org', 'the server you enter for the account']);
  });

  it('shows every POST route with the reason of the plugin under the statement that Auditus cannot prove it only reads', async () => {
    await showPreview();
    expect(textOf(el('#plugin-install-post-warning'))).toContain('Auditus cannot prove that these requests only read');
    const posts = Array.from(el('#plugin-install-post-routes').querySelectorAll('li'));
    expect(posts).toHaveLength(1);
    expect(textOf(posts[0].querySelector('.route'))).toBe('POST api.example.org/search');
    expect(textOf(posts[0].querySelector('.reason'))).toBe('Reason given by the plugin: The service only answers searches over POST.');
    expect(el('#plugin-install-routes').querySelectorAll('li')).toHaveLength(2);
  });

  it('shows plugin texts as plain text, never as markup', async () => {
    await showPreview(previewOf({ name: '<img src=x onerror=alert(1)>', description: '<b>bold</b>' }));
    expect(host.querySelector('img')).toBeNull();
    expect(host.querySelector('b')).toBeNull();
    expect(textOf(el('#plugin-install-name'))).toBe('<img src=x onerror=alert(1)>');
  });

  it('installs exactly the previewed bytes, named by their SHA-256, and closes with the name', async () => {
    await showPreview();
    el<HTMLButtonElement>('#plugin-install-confirm').click();
    await settle(fixture);
    const request = http.expectOne((candidate) => candidate.method === 'POST' && candidate.url === INSTALL_URL);
    expect(request.request.params.get('sha256')).toBe(SHA);
    expect(request.request.params.has('installedSha256')).toBe(false);
    expect(await textOfBlob(request.request.body as Blob)).toBe(ZIP_TEXT);
    expect(textOf(el('#plugin-install-status'))).toContain('being installed');
    request.flush({ id: 'example.lemmy', version: '1.2.0' }, { status: 201, statusText: 'Created' });
    await settle(fixture);
    expect(activeModal.close).toHaveBeenCalledWith({ name: 'Lemmy', updated: false });
  });

  it('keeps the chosen bytes and the preview when the fresh sign-in is cancelled, and installs them on the next confirm', async () => {
    await showPreview();
    el<HTMLButtonElement>('#plugin-install-confirm').click();
    await settle(fixture);
    http.expectOne((candidate) => candidate.method === 'POST' && candidate.url === INSTALL_URL).flush(null, { status: 403, statusText: 'Forbidden' });
    await settle(fixture);
    expect(textOf(el('#plugin-install-error'))).toContain('fresh sign-in');
    expect(el<HTMLButtonElement>('#plugin-install-confirm').disabled).toBe(false);
    el<HTMLButtonElement>('#plugin-install-confirm').click();
    await settle(fixture);
    const again = http.expectOne((candidate) => candidate.method === 'POST' && candidate.url === INSTALL_URL);
    expect(await textOfBlob(again.request.body as Blob)).toBe(ZIP_TEXT);
    expect(again.request.params.get('sha256')).toBe(SHA);
    expect(textOf(el('#plugin-install-error'))).toBe('');
    again.flush({ id: 'example.lemmy', version: '1.2.0' }, { status: 201, statusText: 'Created' });
    await settle(fixture);
    expect(activeModal.close).toHaveBeenCalledWith({ name: 'Lemmy', updated: false });
  });

  it('after a cancelled confirmation dialog asks for the confirmation again and sends nothing on its own', async () => {
    const confirmDialog = vi.fn(() => of(false));
    await open(zipTextFileOf(ZIP_TEXT), [freshSignInInterceptor], [{ provide: StepUpDialogService, useValue: { confirm: confirmDialog } }]);
    previewRequest().flush(previewOf());
    await settle(fixture);
    el<HTMLButtonElement>('#plugin-install-confirm').click();
    await settle(fixture);

    http
      .expectOne((candidate) => candidate.method === 'POST' && candidate.url === INSTALL_URL)
      .flush(null, { status: 403, statusText: 'Forbidden', headers: { [FRESH_SIGN_IN_HEADER]: FRESH_SIGN_IN_REQUIRED } });
    await settle(fixture);

    expect(confirmDialog).toHaveBeenCalledOnce();
    http.expectNone({ method: 'POST', url: INSTALL_URL });
    expect(textOf(el('#plugin-install-error'))).toContain('fresh sign-in');
    expect(el<HTMLButtonElement>('#plugin-install-confirm').disabled).toBe(false);
    expect(activeModal.close).not.toHaveBeenCalled();
  });

  it('names the installed package it compared with, and previews the same bytes again when that package changed meanwhile', async () => {
    const installed = 'b'.repeat(64);
    await showPreview(previewOf({ installedVersion: '1.1.0', installedSha256: installed, newAccess: { hosts: [], postRoutes: [], secretRoutes: [] } }));
    el<HTMLButtonElement>('#plugin-install-confirm').click();
    await settle(fixture);
    const first = http.expectOne((candidate) => candidate.method === 'POST' && candidate.url === INSTALL_URL);
    expect(first.request.params.get('installedSha256')).toBe(installed);
    first.flush(null, { status: 409, statusText: 'Conflict' });
    await settle(fixture);
    const again = previewRequest();
    expect(await textOfBlob(again.request.body as Blob)).toBe(ZIP_TEXT);
    const changed = 'c'.repeat(64);
    again.flush(previewOf({ installedVersion: '1.1.5', installedSha256: changed, newAccess: { hosts: [], postRoutes: [], secretRoutes: [] } }));
    await settle(fixture);
    expect(textOf(el('#plugin-install-error'))).toContain('The installed plugin has changed in the meantime');
    expect(textOf(host)).toContain('Update from version 1.1.5 to 1.2.0');
    expect(activeModal.close).not.toHaveBeenCalled();
    el<HTMLButtonElement>('#plugin-install-confirm').click();
    await settle(fixture);
    const last = http.expectOne((candidate) => candidate.method === 'POST' && candidate.url === INSTALL_URL);
    expect(last.request.params.get('installedSha256')).toBe(changed);
    last.flush({ id: 'example.lemmy', version: '1.2.0' }, { status: 200, statusText: 'OK' });
    await settle(fixture);
    expect(activeModal.close).toHaveBeenCalledWith({ name: 'Lemmy', updated: true });
  });

  it('lists the fields of the account with whether the plugin sees each value', async () => {
    await showPreview(previewOf({ fields: pluginOf().fields }));
    const items = Array.from(el('#plugin-install-fields').querySelectorAll('li')).map((item) => textOf(item));
    expect(items).toEqual(['Server The plugin can see this value.', 'Access token The plugin never sees this value.']);
  });

  it.each([undefined, null])('shows no field list and no error when the preview has no fields (%s)', async (fields) => {
    await showPreview(previewOf({ fields }));
    expect(el('#plugin-install-fields')).toBeNull();
    expect(textOf(el('#plugin-install-error'))).toBe('');
    expect(el('#plugin-install-confirm')).not.toBeNull();
  });

  it('warns clearly about an older version and says so on the confirm button', async () => {
    await showPreview(previewOf({ installedVersion: '1.3.0', isDowngrade: true, newAccess: { hosts: [], postRoutes: [], secretRoutes: [] } }));
    expect(textOf(el('#plugin-install-downgrade'))).toContain('Older version: 1.3.0 is installed, the chosen package is 1.2.0');
    expect(textOf(el('#plugin-install-confirm'))).toBe('Install older version');
  });

  it('for an update names both versions and what access is new', async () => {
    await showPreview(
      previewOf({
        installedVersion: '1.1.0',
        newAccess: {
          hosts: ['new.example.org', '{server}'],
          postRoutes: ['search'],
          secretRoutes: ['inbox'],
          widenedRoutes: ['inbox'],
        },
      }),
    );
    expect(textOf(host)).toContain('Update from version 1.1.0 to 1.2.0');
    const added = Array.from(el('#plugin-install-new-access').querySelectorAll('li')).map((item) => textOf(item));
    expect(added).toEqual([
      'New address: new.example.org',
      'New: the server you enter for the account',
      'New POST request to api.example.org/search. Reason given by the plugin: The service only answers searches over POST.',
      'The request "inbox" now also sends an access.',
      'The request "inbox" ({server}/api/v3/inbox) can now carry more data than before.',
    ]);
    expect(textOf(el('#plugin-install-confirm'))).toBe('Update');
    expect(el('#plugin-install-downgrade')).toBeNull();
  });

  it('treats a missing list of widened routes as empty', async () => {
    await showPreview(previewOf({ installedVersion: '1.1.0', newAccess: { hosts: [], postRoutes: [], secretRoutes: [], widenedRoutes: null } }));
    expect(el('#plugin-install-nothing-new')).not.toBeNull();
  });

  it('names a widened route only by its name when the package has no route of that name', async () => {
    await showPreview(previewOf({ installedVersion: '1.1.0', newAccess: { hosts: [], postRoutes: [], secretRoutes: [], widenedRoutes: ['gone'] } }));
    expect(textOf(el('#plugin-install-new-access'))).toBe('The request "gone" (gone) can now carry more data than before.');
  });

  it('says that an update brings no new access when there is none', async () => {
    await showPreview(previewOf({ installedVersion: '1.1.0', newAccess: { hosts: [], postRoutes: [], secretRoutes: [] } }));
    expect(el('#plugin-install-nothing-new')).not.toBeNull();
  });

  it('names a refusal by its reason code', async () => {
    await refuse({ reason: 'signatureInvalid' });
    expect(textOf(el('#plugin-install-error'))).toContain('The signature of the package does not match');
    expect(el('#plugin-install-confirm')).toBeNull();
    expect(textOf(el('#plugin-install-cancel'))).toBe('Close');
  });

  it('falls back to a generic sentence for an unknown reason code and never shows the code', async () => {
    await refuse({ reason: 'somethingNew' });
    expect(textOf(el('#plugin-install-error'))).toBe('Auditus did not accept the package.');
  });

  it('refuses a file above the size limit without sending it', async () => {
    await open(zipFileOf(new Uint8Array(524289)));
    expect(textOf(el('#plugin-install-error'))).toContain('The package is too large');
  });

  it('does not close while the package is checked, and dismisses on cancel afterwards', async () => {
    await open();
    expect(fixture.componentInstance.allowDismiss()).toBe(false);
    previewRequest().flush(previewOf());
    await settle(fixture);
    el<HTMLButtonElement>('#plugin-install-cancel').click();
    await settle(fixture);
    expect(activeModal.dismiss).toHaveBeenCalled();
  });

  it('installs nothing with an Enter that was held when the focus arrived', async () => {
    await showPreview();

    expect(pressEnter(el('#plugin-install-confirm'), true)).toBe(false);
    await settle(fixture);

    http.expectNone({ method: 'POST', url: INSTALL_URL });
  });
});
