// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { ExplanationSpeakerComponent } from './explanation-speaker.component';

const TEXT = 'The models of the speech recognition run on this computer.';
const EXPLANATION_ID = 'kc-speech-models';
const OTHER_EXPLANATION_ID = 'ai-intro';

describe('ExplanationSpeakerComponent', () => {
  let fixture: ComponentFixture<ExplanationSpeakerComponent>;
  let status: ReturnType<typeof signal<{ ready: boolean } | null>>;
  let spoken: ReturnType<typeof signal<string | null>>;
  let speech: { status: typeof status; explanationSpoken: typeof spoken; readExplanation: ReturnType<typeof vi.fn>; stop: ReturnType<typeof vi.fn> };

  const setup = (voice: { ready: boolean } | null): void => {
    status = signal<{ ready: boolean } | null>(voice);
    spoken = signal<string | null>(null);
    speech = { status, explanationSpoken: spoken, readExplanation: vi.fn(), stop: vi.fn() };
    TestBed.configureTestingModule({
      imports: [ExplanationSpeakerComponent, TranslateModule.forRoot()],
      providers: [{ provide: AssistantSpeechService, useValue: speech }],
    });
    fixture = TestBed.createComponent(ExplanationSpeakerComponent);
    fixture.componentRef.setInput('explanationId', EXPLANATION_ID);
    fixture.componentRef.setInput('text', TEXT);
    fixture.detectChanges();
  };
  const button = (): HTMLButtonElement => (fixture.nativeElement as HTMLElement).querySelector('.explanation-speak') as HTMLButtonElement;

  afterEach(() => TestBed.resetTestingModule());

  it('reads the text aloud under its id when the voice is ready', () => {
    setup({ ready: true });

    button().click();

    expect(speech.readExplanation).toHaveBeenCalledWith(EXPLANATION_ID, TEXT);
    expect(button().getAttribute('aria-label')).toBe('common.explanation.read');
  });

  it('stops the voice with the same button while its own explanation is read', () => {
    setup({ ready: true });
    spoken.set(EXPLANATION_ID);
    fixture.detectChanges();

    expect(button().getAttribute('aria-label')).toBe('common.explanation.stop');
    button().click();

    expect(speech.stop).toHaveBeenCalledTimes(1);
    expect(speech.readExplanation).not.toHaveBeenCalled();
  });

  it('offers to read again while another explanation is read', () => {
    setup({ ready: true });
    spoken.set(OTHER_EXPLANATION_ID);
    fixture.detectChanges();

    expect(button().getAttribute('aria-label')).toBe('common.explanation.read');
  });

  it('does nothing and says why while the voice is not ready', () => {
    setup({ ready: false });

    button().click();

    expect(button().getAttribute('aria-disabled')).toBe('true');
    expect(button().getAttribute('aria-label')).toBe('common.explanation.voice-not-ready');
    expect(speech.readExplanation).not.toHaveBeenCalled();
    expect(speech.stop).not.toHaveBeenCalled();
  });

  it('does nothing when the voice status could not be loaded', () => {
    setup(null);

    button().click();

    expect(button().getAttribute('aria-disabled')).toBe('true');
    expect(speech.readExplanation).not.toHaveBeenCalled();
  });
});
