// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame';
import { TranslateService } from '@ngx-translate/core';
import { AssistantActionCard } from '../../../domain/models/assistant/assistant-action-card.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AssistantActionCardComponent } from './assistant-action-card.component';
import { pressEnter } from '@cogiart/common/core/refuse-held-key/press-keys.testing';

const pending: AssistantActionCard = {
  pendingId: 'p-1',
  logId: null,
  kind: 'DailyTokenLimit',
  state: 'pending',
  count: 0,
  notes: [],
  value: '0',
  before: '40000',
  canUndo: false,
};

describe('AssistantActionCardComponent', () => {
  let fixture: ComponentFixture<AssistantActionCardComponent>;

  const render = async (card: AssistantActionCard, busy = false): Promise<HTMLElement> => {
    fixture.componentRef.setInput('card', card);
    fixture.componentRef.setInput('busy', busy);
    await settle(fixture);
    return fixture.nativeElement as HTMLElement;
  };

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [AssistantActionCardComponent], providers: [englishTranslation()] });
    useEnglish();
    fixture = TestBed.createComponent(AssistantActionCardComponent);
  });

  it('shows a waiting token limit of 0 as AI off with confirm and cancel as icons with labels, and no undo', async () => {
    const element = await render(pending);

    expect(textOf(element.querySelector('.action-text'))).toBe('AI off: daily limit 0 tokens (was 40000)');
    expect(textOf(element.querySelector('.action-state'))).toBe('Waiting for your confirmation (5 minutes)');
    expect(element.querySelector('.action-confirm')?.getAttribute('aria-label')).toBe('Carry out');
    expect(element.querySelector('.action-cancel')?.getAttribute('aria-label')).toBe('Discard');
    expect(textOf(element.querySelector('.action-confirm'))).toBe('');
    expect(element.querySelector('.action-undo')).toBeNull();
  });

  it.each([
    ['de', 'Stimme auf Stimme F3 (weiblich) setzen (bisher Stimme M4 (männlich))'],
    ['en', 'Set the voice to Voice F3 (female) (was Voice M4 (male))'],
    ['fr', 'Choisir la voix Voix F3 (féminine) (avant Voix M4 (masculine))'],
    ['it', 'Imposta la voce Voce F3 (femminile) (prima Voce M4 (maschile))'],
  ])('names the current and the new voice as the voice select does (%s)', async (language, text) => {
    TestBed.inject(TranslateService).use(language);
    const element = await render({ ...pending, kind: 'ReplyVoice', value: 'supertonic:F3', before: 'supertonic:M4' });

    expect(textOf(element.querySelector('.action-text'))).toBe(text);
  });

  it('keeps a voice it does not know as it is', async () => {
    const element = await render({ ...pending, kind: 'ReplyVoice', value: 'other:X1', before: 'supertonic:M4' });

    expect(textOf(element.querySelector('.action-text'))).toBe('Set the voice to other:X1 (was Voice M4 (male))');
  });

  it('emits confirm and cancel, and disables them while busy', async () => {
    const confirmed = vi.fn();
    const cancelled = vi.fn();
    fixture.componentInstance.confirmed.subscribe(confirmed);
    fixture.componentInstance.cancelled.subscribe(cancelled);
    const element = await render(pending);

    (element.querySelector('.action-confirm') as HTMLButtonElement).click();
    (element.querySelector('.action-cancel') as HTMLButtonElement).click();
    expect(confirmed).toHaveBeenCalledTimes(1);
    expect(cancelled).toHaveBeenCalledTimes(1);

    await render(pending, true);
    expect((element.querySelector('.action-confirm') as HTMLButtonElement).disabled).toBe(true);
  });

  it('lists the topics Auditus read and offers undo for an executed action', async () => {
    const undone = vi.fn<() => void>();
    fixture.componentInstance.undone.subscribe(undone);
    const element = await render({
      ...pending,
      kind: 'NotesKeptOpen',
      value: 'true',
      count: 1,
      state: 'executed',
      logId: 'l-1',
      canUndo: true,
      notes: [{ id: 'n', topic: 'Invoice <b>March</b>' }],
    });

    expect(textOf(element.querySelector('.action-text'))).toBe('Keep 1 note(s) open');
    expect(textOf(element.querySelector('.action-notes'))).toBe('Invoice <b>March</b>');
    expect(element.querySelector('.action-notes b')).toBeNull();
    expect(element.querySelector('.action-confirm')).toBeNull();
    (element.querySelector('.action-undo') as HTMLButtonElement).click();
    expect(undone).toHaveBeenCalledTimes(1);
  });

  it('neither confirms nor cancels nor undoes with a held Enter', async () => {
    const confirmed = vi.fn();
    const cancelled = vi.fn();
    const undone = vi.fn<() => void>();
    fixture.componentInstance.confirmed.subscribe(confirmed);
    fixture.componentInstance.cancelled.subscribe(cancelled);
    fixture.componentInstance.undone.subscribe(undone);
    const element = await render({ ...pending, canUndo: true });

    for (const selector of ['.action-confirm', '.action-cancel', '.action-undo']) pressEnter(element.querySelector(selector) as HTMLButtonElement, true);
    expect([confirmed, cancelled, undone].flatMap((spy) => spy.mock.calls)).toEqual([]);

    pressEnter(element.querySelector('.action-confirm') as HTMLButtonElement);
    expect(confirmed).toHaveBeenCalledTimes(1);
  });
});

describe('AssistantActionCardComponent inside a page of several apps', () => {
  const OWN_ORIGIN = 'http://127.0.0.1:5080';
  let fixture: ComponentFixture<AssistantActionCardComponent>;
  let confirmed: ReturnType<typeof vi.fn<() => void>>;
  let open: ReturnType<typeof vi.spyOn>;

  const press = async (card: AssistantActionCard, selector: string): Promise<void> => {
    fixture.componentRef.setInput('card', card);
    await settle(fixture);
    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>(selector)!.click();
  };

  beforeEach(() => {
    open = vi.spyOn(window, 'open').mockReturnValue(null);
    confirmed = vi.fn<() => void>();
    TestBed.configureTestingModule({
      imports: [AssistantActionCardComponent],
      providers: [englishTranslation(), { provide: KC_FRAME_OUTSIDE, useValue: { ownAddress: OWN_ORIGIN } }],
    });
    useEnglish();
    fixture = TestBed.createComponent(AssistantActionCardComponent);
    fixture.componentInstance.confirmed.subscribe(confirmed);
  });

  afterEach(() => open.mockRestore());

  it('opens the own page for the yes to a change of a setting and answers nothing', async () => {
    await press(pending, '.action-confirm');

    expect(confirmed).not.toHaveBeenCalled();
    expect(open).toHaveBeenCalledWith(`${OWN_ORIGIN}/settings#ai`, '_blank', 'noopener,noreferrer');
  });

  it('opens the own page for the undo of a change of a setting', async () => {
    const undone = vi.fn<() => void>();
    fixture.componentInstance.undone.subscribe(undone);

    await press({ ...pending, kind: 'ReplyVoice', state: 'executed', logId: 'l-1', canUndo: true }, '.action-undo');

    expect(undone).not.toHaveBeenCalled();
    expect(open).toHaveBeenCalledWith(`${OWN_ORIGIN}/settings#speech`, '_blank', 'noopener,noreferrer');
  });

  it.each(['AutomaticReading', 'ReadingInterval', 'SpokenReplies'] as const)('answers %s where the card stands', async (kind) => {
    await press({ ...pending, kind }, '.action-confirm');

    expect(confirmed).toHaveBeenCalledOnce();
    expect(open).not.toHaveBeenCalled();
  });

  it.each(['AutomaticReading', 'ReadingInterval', 'SpokenReplies'] as const)('undoes %s where the card stands', async (kind) => {
    const undone = vi.fn<() => void>();
    fixture.componentInstance.undone.subscribe(undone);

    await press({ ...pending, kind, state: 'executed', logId: 'l-1', canUndo: true }, '.action-undo');

    expect(undone).toHaveBeenCalledOnce();
    expect(open).not.toHaveBeenCalled();
  });

  it('keeps the yes to work on notes where the card stands', async () => {
    await press({ ...pending, kind: 'NotesKeptOpen' }, '.action-confirm');

    expect(confirmed).toHaveBeenCalledOnce();
    expect(open).not.toHaveBeenCalled();
  });
});
