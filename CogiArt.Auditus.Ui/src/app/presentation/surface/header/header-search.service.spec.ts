// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { WAIT } from '../../../application/polling/wait.token';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { HEADER_SEARCH_ROUTE_DATA, MESSAGES_HEADER_SEARCH, NOTES_HEADER_SEARCH } from './header-search.constants';
import { HeaderSearchService } from './header-search.service';

@Component({ selector: 'app-page-stub', template: '' })
class PageStubComponent {}

describe('HeaderSearchService', () => {
  let search: HeaderSearchService;
  let router: Router;
  let wait: ManualWait;

  const settle = () => new Promise<void>((resolve) => setTimeout(resolve));

  const create = async (url: string): Promise<void> => {
    wait = new ManualWait();
    TestBed.configureTestingModule({
      providers: [
        HeaderSearchService,
        provideRouter([
          { path: 'notes', component: PageStubComponent, data: { [HEADER_SEARCH_ROUTE_DATA]: NOTES_HEADER_SEARCH } },
          { path: 'messages', component: PageStubComponent, data: { [HEADER_SEARCH_ROUTE_DATA]: MESSAGES_HEADER_SEARCH } },
          { path: 'mailboxes', component: PageStubComponent },
        ]),
        { provide: WAIT, useValue: wait.wait },
      ],
    });
    router = TestBed.inject(Router);
    await router.navigateByUrl(url);
    search = TestBed.inject(HeaderSearchService);
  };

  const navigate = async (url: string): Promise<void> => {
    await router.navigateByUrl(url);
    await settle();
  };

  it('names the search of the shown page and none on a page without search data', async () => {
    await create('/notes');
    expect(search.page()).toEqual(NOTES_HEADER_SEARCH);

    await navigate('/messages');
    expect(search.page()).toEqual(MESSAGES_HEADER_SEARCH);

    await navigate('/mailboxes');
    expect(search.page()).toBeNull();
  });

  it('shows the term of the address', async () => {
    await create('/notes?q=anna');

    expect(search.term()).toBe('anna');
  });

  it('puts the trimmed term into the address after the debounce, and keeps the spaces typed so far', async () => {
    await create('/notes');

    search.type('anna ');
    await settle();
    expect(router.url).toBe('/notes');

    wait.elapse();
    await settle();

    expect(router.url).toBe('/notes?q=anna');
    expect(search.term()).toBe('anna ');
  });

  it('waits again for every further letter and puts only the last term into the address', async () => {
    await create('/notes');

    search.type('an');
    search.type('ann');

    expect(wait.pendingCount).toBe(1);
    wait.elapse();
    await settle();
    expect(router.url).toBe('/notes?q=ann');
  });

  it('puts only the first five words of six typed words into the address, and keeps all six in the field', async () => {
    await create('/notes');

    search.type('one two  three four five six');
    search.submit('one two  three four five six');
    await settle();

    expect(router.url).toBe('/notes?q=one%20two%20three%20four%20five');
    expect(search.term()).toBe('one two  three four five six');
  });

  it('puts the term into the address at once on submit, ends the waiting one, and removes it when the field is emptied', async () => {
    await create('/messages?q=shop');

    search.type('club');
    search.submit('club');
    await settle();
    expect(router.url).toBe('/messages?q=club');
    expect(wait.pendingCount).toBe(0);

    search.submit('   ');
    await settle();
    expect(router.url).toBe('/messages');
  });

  it('replaces the history entry instead of adding one per search', async () => {
    await create('/notes');
    const navigateSpy = vi.spyOn(router, 'navigate');

    search.submit('anna');

    expect(navigateSpy.mock.calls[0][1]).toMatchObject({ replaceUrl: true, queryParamsHandling: 'merge' });
  });

  it('drops a term still waiting for its debounce when another page with a search opens', async () => {
    await create('/notes');

    search.type('bob');
    await navigate('/messages');

    expect(wait.pendingCount).toBe(0);
    expect(router.url).toBe('/messages');
    expect(search.term()).toBe('');
  });

  it('follows the address when it changes from outside, and is cleared when another page opens', async () => {
    await create('/notes?q=anna');

    await navigate('/notes?q=bob');
    expect(search.term()).toBe('bob');

    await navigate('/messages');
    expect(search.term()).toBe('');

    search.submit('shop');
    await settle();
    await navigate('/notes');
    expect(search.term()).toBe('');
  });
});
