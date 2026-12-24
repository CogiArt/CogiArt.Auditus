// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, TemplateRef, viewChild } from '@angular/core';
import { ComponentFixture, DeferBlockBehavior, TestBed } from '@angular/core/testing';
import { KcUnsavedInputService } from '@cogiart/common/core';
import { provideRouter, Router } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { WAIT } from '../../../application/polling/wait.token';
import { sessionExpiredInterceptor } from '../../../application/session/session-expired.interceptor';
import { SessionService } from '../../../application/session/session.service';
import { settle } from '../../../testing/dom.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { inModal, modalAccessibleName, modalIsOpen, noAnimationProvider, renderAll } from '../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { HEADER_SEARCH_ROUTE_DATA, MESSAGES_HEADER_SEARCH, NOTES_HEADER_SEARCH } from '../header/header-search.constants';
import { HeaderSlotService } from '../header/header-slot.service';
import { ShellComponent } from './shell.component';

@Component({ selector: 'app-page-stub', template: '' })
class PageStubComponent {}

@Component({
  selector: 'app-slot-source',
  template: `<ng-template #menu><span class="slot-content">Menu</span></ng-template>`,
})
class SlotSourceComponent {
  readonly menu = viewChild.required<TemplateRef<unknown>>('menu');
}

describe('ShellComponent header', () => {
  let fixture: ComponentFixture<ShellComponent>;
  let host: HTMLElement;
  let router: Router;

  const create = async (url: string): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [ShellComponent],
      deferBlockBehavior: DeferBlockBehavior.Manual,
      providers: [
        provideHttpClient(withInterceptors([sessionExpiredInterceptor])),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'notes', component: PageStubComponent, data: { [HEADER_SEARCH_ROUTE_DATA]: NOTES_HEADER_SEARCH } },
          { path: 'messages', component: PageStubComponent, data: { [HEADER_SEARCH_ROUTE_DATA]: MESSAGES_HEADER_SEARCH } },
          { path: 'mailboxes', component: PageStubComponent },
        ]),
        englishTranslation(),
        noAnimationProvider,
        { provide: WAIT, useValue: new ManualWait().wait },
      ],
    });
    useEnglish();
    router = TestBed.inject(Router);
    vi.spyOn(router, 'navigate');
    TestBed.inject(SessionService).state.set('SignedIn');
    await router.navigateByUrl(url);
    fixture = TestBed.createComponent(ShellComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const input = (): HTMLInputElement | null => host.querySelector('.kc-frame-search input');

  afterEach(() => {
    TestBed.inject(NgbModal).dismissAll();
    TestBed.inject(HttpTestingController).match(() => true);
    TestBed.resetTestingModule();
    vi.restoreAllMocks();
    document.documentElement.removeAttribute('lang');
  });

  it('shows the search of the page as a named landmark, with placeholder, length limit and the term of the address', async () => {
    await create('/notes?q=anna');

    expect(host.querySelector('[role="search"]')?.getAttribute('aria-label')).toBe('Search');
    expect(input()?.placeholder).toBe('Search notes: sender, subject or text');
    expect(input()?.getAttribute('aria-label')).toBe('Search notes: sender, subject or text');
    expect(input()?.getAttribute('maxlength')).toBe('100');
    expect(input()?.value).toBe('anna');
  });

  it('conceals the search on a page without search data', async () => {
    await create('/mailboxes');

    expect(host.querySelector('[role="search"]')?.classList.contains('kc-frame-concealed')).toBe(true);
    expect(host.querySelector('[role="search"]')?.hasAttribute('inert')).toBe(true);
  });

  it('puts the term into the address on Enter', async () => {
    await create('/messages');
    const field = input() as HTMLInputElement;

    field.value = 'club';
    field.dispatchEvent(new Event('input'));
    field.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    await settle(fixture);

    expect(router.url).toBe('/messages?q=club');
  });

  it('shows the menu of the page next to the search while the page gives one', async () => {
    await create('/notes');
    const source = TestBed.createComponent(SlotSourceComponent);
    source.detectChanges();
    const slot = TestBed.inject(HeaderSlotService);

    slot.show(source.componentInstance.menu());
    await settle(fixture);
    expect(host.querySelector('.kc-frame-slot .slot-content')?.textContent).toBe('Menu');
    expect(input()).not.toBeNull();

    slot.clear(source.componentInstance.menu());
    await settle(fixture);
    expect(host.querySelector('.kc-frame-slot')).toBeNull();
  });

  it('counts an open dialog as input a full reload would lose', async () => {
    await create('/notes');
    const unsaved = TestBed.inject(KcUnsavedInputService);
    expect(unsaved.hasUnsavedInput()).toBe(false);

    (host.querySelector('.kc-frame-sign-out') as HTMLButtonElement).click();
    TestBed.inject(HttpTestingController).expectOne('/api/session/second-factor').flush({ totpEnabled: false });
    await vi.waitFor(() => expect(modalIsOpen()).toBe(true));

    expect(unsaved.hasUnsavedInput()).toBe(true);
  });

  it('names the sign-out question and closes it when the frame ends', async () => {
    await create('/notes');

    (host.querySelector('.kc-frame-sign-out') as HTMLButtonElement).click();
    TestBed.inject(HttpTestingController).expectOne('/api/session/second-factor').flush({ totpEnabled: false });
    await vi.waitFor(() => expect(modalIsOpen()).toBe(true));
    await renderAll(fixture);

    expect(modalAccessibleName()).toBe('Sign out');
    expect(inModal('.modal-body').textContent).toContain('Other devices stay signed in');
    expect(inModal('.modal-body').textContent).not.toContain('every');

    fixture.destroy();
    await renderAll(fixture);
    expect(modalIsOpen()).toBe(false);
  });
});
