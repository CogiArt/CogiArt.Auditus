// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { LiabilityNoticeComponent } from './liability-notice.component';

describe('LiabilityNoticeComponent', () => {
  const create = (language: string): HTMLElement => {
    TestBed.configureTestingModule({
      imports: [LiabilityNoticeComponent],
      providers: [importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } }))],
    });
    TestBed.inject(TranslateService).use(language);
    const fixture = TestBed.createComponent(LiabilityNoticeComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  afterEach(() => TestBed.resetTestingModule());

  it('states the warranty exclusion of the licence with the legal reservation and every limit of the notes', () => {
    const host = create('en');

    expect(host.textContent).toContain('without any warranty');
    expect(host.textContent).toContain('AGPL-3.0-only licence (sections 15 and 16)');
    expect(host.textContent).toContain('to the extent permitted by law');
    expect(host.textContent).toContain('intent and gross negligence remains unaffected');
    expect(host.textContent).toContain('Notes created by an AI can be wrong or incomplete, including deadlines and importance');
    expect(host.textContent).toContain('no guarantee that Distill captures every message');
    expect(host.textContent).toContain('does not replace reading important messages in the original');
    expect(host.textContent).toContain('You are responsible for backing up your data and sign-ins');
  });

  it.each([
    ['de', 'ohne jede Gewähr', 'bist du selbst verantwortlich'],
    ['fr', 'sans aucune garantie', 'vos données et de vos accès relève de votre responsabilité'],
    ['it', 'senza alcuna garanzia', 'dei tuoi dati e dei tuoi accessi è tua responsabilità'],
  ])('shows the notice in %s with the right form of address', (language, warranty, address) => {
    const host = create(language);

    expect(host.textContent).toContain(warranty);
    expect(host.textContent).toContain(address);
  });

  it('only informs: there is nothing to tick, accept or submit', () => {
    const host = create('en');

    expect(host.querySelectorAll('input, button, form, select, textarea')).toHaveLength(0);
  });
});
