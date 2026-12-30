// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AssistantActionLogItem } from '../../../domain/models/assistant/assistant-action-log-item.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ChangeLogCardComponent } from './change-log-card.component';

const LOG_URL = '/api/assistant/actions';
const ITEM: AssistantActionLogItem = {
  id: '1',
  createdUtc: '2026-12-05T08:00:00Z',
  kind: 'AutomaticReading',
  origin: 'SettingsPage',
  outcome: 'Executed',
  targetCount: 0,
  beforeValue: 'true',
  afterValue: 'false',
  undone: false,
};

describe('ChangeLogCardComponent', () => {
  let fixture: ComponentFixture<ChangeLogCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (answer: readonly AssistantActionLogItem[] | null): Promise<TestRequest> => {
    TestBed.configureTestingModule({
      imports: [ChangeLogCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ChangeLogCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    const request = http.expectOne((candidate) => candidate.method === 'GET' && candidate.url === LOG_URL);
    if (answer !== null) {
      request.flush(answer);
      await settle(fixture);
    }
    return request;
  };

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.change'));
  const part = (row: HTMLElement, selector: string): string => textOf(row.querySelector(selector));

  afterEach(() => {
    try {
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  it('shows what changed, the old and the new value, when and from where', async () => {
    await create([ITEM]);

    expect(textOf(host.querySelector('#change-log-title'))).toBe('Log: changes');
    expect(part(rows()[0], '.change-name')).toBe('Automatic reading');
    expect(part(rows()[0], '.change-values')).toBe('Before: on · After: off');
    expect(part(rows()[0], '.change-detail')).toMatch(/\d{2}:\d{2}.*· saved in the settings$/);
  });

  it('says what of the settings is recorded and how far the list goes', async () => {
    await create([]);

    const hint = textOf(host.querySelector('.record-hint'));
    expect(hint).toContain('last 30 days');
    expect(hint).toContain('500 entries');
    expect(hint).toContain('only automatic reading and its interval, the briefing and the language of the notification messages');
    expect(hint).toContain('not reading aloud, the voice or the daily limit');
  });

  it('words an unknown entry and an entry that changed nothing without breaking', async () => {
    await create([
      { ...ITEM, id: '2', kind: 'SomethingNew', origin: 'Elsewhere', beforeValue: null, afterValue: null },
      { ...ITEM, id: '3', kind: 'DailyTokenLimit', origin: 'ConfirmIcon', outcome: 'Refused' },
      { ...ITEM, id: '4', kind: 'NotesDone', origin: 'Direct', afterValue: 'true', targetCount: 2, undone: true },
    ]);

    expect(rows().map((row) => part(row, '.change-name'))).toEqual(['Another change', 'Daily limit of tokens', 'Mark 2 note(s) as done']);
    expect(rows().map((row) => row.querySelector('.change-values'))).toEqual([null, null, null]);
    expect(part(rows()[0], '.change-detail')).toContain('· unknown origin');
    expect(part(rows()[1], '.change-detail')).toContain('· Not carried out: Auditus refused the value');
    expect(part(rows()[2], '.change-detail')).toContain('· Undone');
  });

  it('offers nothing but reading the list again', async () => {
    await create([{ ...ITEM, canUndo: true } as AssistantActionLogItem]);

    expect(Array.from(host.querySelectorAll('button, input, select, textarea, a')).map((control) => control.id)).toEqual(['change-log-reload']);
  });

  it('reads the list again on the button and shows it from its first page', async () => {
    const items = Array.from({ length: 12 }, (_, index) => ({ ...ITEM, id: String(index) }));
    await create(items);
    const links = Array.from(host.querySelectorAll('ngb-pagination a.page-link'));
    (links.find((link) => textOf(link) === '2') as HTMLElement).click();
    await settle(fixture);

    (host.querySelector('#change-log-reload') as HTMLButtonElement).click();
    http.expectOne(LOG_URL).flush([{ ...ITEM, id: 'new', kind: 'ReadingInterval', beforeValue: '30', afterValue: '60' }, ...items]);
    await settle(fixture);

    expect(rows()).toHaveLength(10);
    expect(part(rows()[0], '.change-name')).toBe('Reading interval');
  });

  it('shows the log page by page and asks the server once', async () => {
    const items = Array.from({ length: 12 }, (_, index) => ({ ...ITEM, id: String(index), createdUtc: ITEM.createdUtc }));
    await create(items);
    expect(rows()).toHaveLength(10);

    const links = Array.from(host.querySelectorAll('ngb-pagination a.page-link'));
    (links.find((link) => textOf(link) === '2') as HTMLElement).click();
    await settle(fixture);

    expect(rows()).toHaveLength(2);
  });

  it('says so when nothing was changed', async () => {
    await create([]);

    expect(textOf(host.querySelector('#change-log-empty'))).toBe('No changes yet.');
    expect(host.querySelector('app-simple-pagination')).toBeNull();
  });

  it('names a failed load and lists nothing', async () => {
    const request = await create(null);
    request.flush(null, { status: 500, statusText: 'Server Error' });
    await settle(fixture);

    expect(host.querySelector('.log-error')?.getAttribute('role')).toBe('alert');
    expect(textOf(host.querySelector('.log-error'))).not.toBe('');
    expect(rows()).toEqual([]);
  });

  it('shows no error text for a 401, the sign-in page takes over', async () => {
    const request = await create(null);
    request.flush(null, { status: 401, statusText: 'Unauthorized' });
    await settle(fixture);

    expect(host.querySelector('.log-error')).toBeNull();
  });

  it('names a failed load for an answer that is not a list', async () => {
    const request = await create(null);
    request.flush({ items: [] });
    await settle(fixture);

    expect(host.querySelector('.log-error')?.getAttribute('role')).toBe('alert');
    expect(rows()).toEqual([]);
  });
});
