// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { answerOwnAi } from '../../../../testing/shared-ai.testing';
import { APP_BASE_HREF, BrowserPlatformLocation, PlatformLocation } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ChangeDetectionStrategy, Component, importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Route, Router, RouterOutlet, UrlSegment, UrlSegmentGroup } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { LanguageService } from '@cogiart/common/language';
import { routes } from '../../../../app.routes';
import { NoteFocusRequestService } from '../../../../application/notes/note-focus-request.service';
import { NoteListItem } from '../../../../domain/models/notes/note-list-item.interface';
import { BundledTranslateLoader } from '../../../../testing/bundled-translate-loader.testing';
import { noteOf } from '../../../../testing/note.testing';
import { ToastService } from '../../../toast/toast.service';
import { NotesComponent } from '../notes.component';
import { noteLinkMatcher } from './note-link.matcher';

const ID = '0f1e2d3c-4b5a-6978-8796-a5b4c3d2e1f0';
const OTHER_ID = '11111111-2222-3333-4444-555555555555';
const NOT_FOUND = 'This note does not exist (any more).';

@Component({ imports: [RouterOutlet], template: '<router-outlet />', changeDetection: ChangeDetectionStrategy.OnPush })
class HostComponent {}

@Component({ template: '', changeDetection: ChangeDetectionStrategy.OnPush })
class BlankComponent {}

const linkRoute = (): Route => {
  const shell = routes.find((route) => route.path === '' && route.children !== undefined);
  const found = shell?.children?.find((route) => route.matcher === noteLinkMatcher);
  if (found === undefined) throw new Error('The link route is missing from the pages of the shell.');
  return found;
};

describe('the link to one note', () => {
  let fixture: ComponentFixture<HostComponent>;
  let router: Router;
  let http: HttpTestingController;
  let notesPageOpens = true;
  let notesPageElsewhere = false;
  let notes: readonly NoteListItem[] = [];
  const methods: string[] = [];
  const listRequests: TestRequest[] = [];

  const answer = (request: TestRequest): void => {
    const { url, method, params } = request.request;
    methods.push(method);
    if (url === '/api/notes') {
      listRequests.push(request);
      const items = params.has('focus') || notes.length < 2 ? notes : notes.slice(0, 1);
      request.flush({ items, totalCount: notes.length, page: 1, pageSize: 50 });
    } else if (url === '/api/notes/counts') {
      request.flush({ open: notes.length, done: 0, listedAtUtc: '2026-11-28T09:00:00.000Z', openDigest: 'a', steppedBackDigest: 'b' });
    } else {
      request.flush([]);
    }
  };

  const settle = async (): Promise<void> => {
    for (let round = 0; round < 8; round++) {
      fixture.detectChanges();
      await new Promise((resolve) => setTimeout(resolve));
      await fixture.whenStable();
      answerOwnAi(http);
      http.match(() => true).filter((request) => !request.cancelled).forEach(answer);
    }
    fixture.detectChanges();
  };

  const open = async (address: string): Promise<void> => {
    await router.navigateByUrl(address);
    await settle();
  };

  const focusedNote = (): string | null => document.activeElement?.getAttribute('data-note-id') ?? null;

  beforeEach(async () => {
    notesPageOpens = true;
    notesPageElsewhere = false;
    notes = [noteOf({ messageRefId: OTHER_ID }), noteOf({ messageRefId: ID, state: 'Done' })];
    methods.length = 0;
    listRequests.length = 0;
    TestBed.configureTestingModule({
      imports: [HostComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          linkRoute(),
          { path: 'notes', component: NotesComponent, canActivate: [() => (notesPageElsewhere ? TestBed.inject(Router).parseUrl('/login') : notesPageOpens)] },
          { path: '**', component: BlankComponent },
        ]),
        { provide: APP_BASE_HREF, useValue: '/auditus' },
        { provide: PlatformLocation, useClass: BrowserPlatformLocation },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(LanguageService).start();
    TestBed.inject(TranslateService).use('en');
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    fixture = TestBed.createComponent(HostComponent);
    document.body.appendChild(fixture.nativeElement as HTMLElement);
  });

  afterEach(() => {
    (fixture.nativeElement as HTMLElement).remove();
    window.history.replaceState(null, '', '/');
  });

  it('shows the note on the first load, among all notes and without a filter', async () => {
    await open(`/notes/${ID}`);

    expect(router.url).toBe('/notes?state=All');
    expect(focusedNote()).toBe(ID);
    expect(listRequests.at(-1)?.request.params.get('focus')).toBe(ID);
    expect(listRequests.at(-1)?.request.params.get('state')).toBe('All');
    expect(methods.filter((method) => method !== 'GET')).toEqual([]);
  });

  it('drops a filter and a search of the list, and every other text of the address', async () => {
    await open('/notes?account=a-1&q=roof&importance=5');

    await open(`/notes/${ID}?q=injected&account=a-2#top`);

    expect(router.url).toBe('/notes?state=All');
    expect(focusedNote()).toBe(ID);
  });

  it('shows the note when the list of all notes is open already', async () => {
    await open('/notes?state=All');

    await open(`/notes/${ID}`);

    expect(focusedNote()).toBe(ID);
  });

  it('answers the same link a second time', async () => {
    await open(`/notes/${ID}`);
    (document.activeElement as HTMLElement).blur();

    await open(`/notes/${ID}`);

    expect(focusedNote()).toBe(ID);
  });

  it('follows the address the frame around the apps writes, below the own base path', async () => {
    router.initialNavigation();
    await settle();

    window.history.pushState(null, '', `/auditus/notes/${ID}`);
    window.dispatchEvent(new PopStateEvent('popstate'));
    await settle();

    expect(focusedNote()).toBe(ID);
    expect(window.location.pathname).toBe('/auditus/notes');
  });

  it('says in one sentence that a note does not exist, and changes nothing', async () => {
    const error = vi.spyOn(TestBed.inject(ToastService), 'showError');
    notes = [noteOf({ messageRefId: OTHER_ID })];

    await open(`/notes/${ID}`);

    expect(error).toHaveBeenCalledTimes(1);
    expect(error).toHaveBeenCalledWith(NOT_FOUND);
    expect(TestBed.inject(NoteFocusRequestService).pending()).toBeNull();
    expect(methods.filter((method) => method !== 'GET')).toEqual([]);
  });

  it('keeps no request for later when the notes page does not open', async () => {
    notesPageOpens = false;

    await open(`/notes/${ID}`);

    expect(TestBed.inject(NoteFocusRequestService).pending()).toBeNull();
  });

  it('keeps no request for later when a guard leads to another page, such as the sign-in', async () => {
    notesPageElsewhere = true;

    await open(`/notes/${ID}`);

    expect(router.url).toBe('/login');
    expect(TestBed.inject(NoteFocusRequestService).pending()).toBeNull();
  });
});

describe('the link to one note among the real pages', () => {
  const pages = routes.find((route) => route.path === '' && route.children !== undefined)?.children ?? [];

  const matched = async (address: string): Promise<Route | null> => {
    TestBed.configureTestingModule({ providers: [provideRouter([{ path: '', children: pages }, { path: '**', children: [] }])] });
    const router = TestBed.inject(Router);
    await router.navigateByUrl(address);
    let route = router.routerState.snapshot.root;
    while (route.firstChild) route = route.firstChild;
    return route.routeConfig;
  };

  it('is matched by the link route', async () => {
    expect((await matched(`/notes/${ID}`))?.matcher).toBe(noteLinkMatcher);
  });

  it.each([[`/notes/${ID};x=1`], [`/notes/${ID}/done`], ['/notes/1']])('leaves %s to the catch-all route', async (address) => {
    expect((await matched(address))?.path).toBe('**');
  });
});

describe('noteLinkMatcher', () => {
  const match = (...segments: UrlSegment[]) => noteLinkMatcher(segments, new UrlSegmentGroup(segments, {}), {});
  const segment = (path: string, parameters: Record<string, string> = {}): UrlSegment => new UrlSegment(path, parameters);

  it('takes notes/ and an identifier in lower-case hex', () => {
    expect(match(segment('notes'), segment(ID))?.posParams?.['id'].path).toBe(ID);
  });

  it.each([
    ['upper case', [segment('notes'), segment('0F1E2D3C-4B5A-6978-8796-A5B4C3D2E1F0')]],
    ['braces', [segment('notes'), segment(`{${ID}}`)]],
    ['no dashes', [segment('notes'), segment(ID.replaceAll('-', ''))]],
    ['text around it', [segment('notes'), segment(`${ID}x`)]],
    ['a further segment', [segment('notes'), segment(ID), segment('done')]],
    ['a parameter on the identifier', [segment('notes'), segment(ID, { x: '1' })]],
    ['a parameter on the page', [segment('notes', { x: '1' }), segment(ID)]],
    ['another page', [segment('messages'), segment(ID)]],
    ['no identifier', [segment('notes')]],
  ])('does not take %s', (_name, segments) => {
    expect(match(...segments)).toBeNull();
  });
});
