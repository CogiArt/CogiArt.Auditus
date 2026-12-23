// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The search of the shown page, for the search field of the shared frame: only a route with search data (route data "search") has
 * one. The term lives in the query parameter "q" of the page, so the page reads it from its route and reload and back keep it.
 * Typing writes the trimmed term into the address after the debounce, submit at once, replacing the history entry. The field
 * follows the address and is emptied when another page opens; a term still waiting for its debounce ends with the page it was
 * typed on. The shell provides it, so it ends with the frame.
 * @param page - The search of the shown page; null when it has none
 * @param term - Text of the field, with the spaces as typed
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Route, Router } from '@angular/router';
import { filter, Subscription } from 'rxjs';
import { WAIT } from '../../../application/polling/wait.token';
import { SEARCH_QUERY_PARAMETER } from '../../../domain/constants/search.constants';
import { normalizeSearchText } from '../../../domain/helpers/search-text.helper';
import { HEADER_SEARCH_DEBOUNCE_MS, HEADER_SEARCH_ROUTE_DATA } from './header-search.constants';
import { HeaderSearch } from './header-search.interface';

@Injectable()
export class HeaderSearchService {
  private readonly router = inject(Router);
  private readonly wait = inject(WAIT);

  private readonly shownPage = signal<HeaderSearch | null>(null);
  private readonly text = signal('');
  readonly page = this.shownPage.asReadonly();
  readonly term = this.text.asReadonly();

  private searchedPage: Route | null = null;
  private applied = '';
  private pending: Subscription | null = null;

  constructor() {
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.followRoute());
    inject(DestroyRef).onDestroy(() => this.cancelPending());
    this.followRoute();
  }

  type(text: string): void {
    this.text.set(text);
    this.cancelPending();
    this.pending = this.wait(HEADER_SEARCH_DEBOUNCE_MS).subscribe(() => this.apply(text));
  }

  submit(text: string): void {
    this.text.set(text);
    this.apply(text);
  }

  private apply(text: string): void {
    this.cancelPending();
    this.applied = text;
    void this.router.navigate([], {
      queryParams: { [SEARCH_QUERY_PARAMETER]: normalizeSearchText(text) || null },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  private followRoute(): void {
    let route = this.router.routerState.snapshot.root;
    while (route.firstChild) route = route.firstChild;
    const address = route.queryParamMap.get(SEARCH_QUERY_PARAMETER) ?? '';
    const samePage = route.routeConfig === this.searchedPage;
    this.searchedPage = route.routeConfig;
    this.shownPage.set((route.data[HEADER_SEARCH_ROUTE_DATA] as HeaderSearch | undefined) ?? null);
    if (samePage && normalizeSearchText(this.applied) === address) return;
    this.cancelPending();
    this.applied = address;
    this.text.set(address);
  }

  private cancelPending(): void {
    this.pending?.unsubscribe();
    this.pending = null;
  }
}
