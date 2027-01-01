// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { PrivacyComponent } from './privacy.component';

describe('PrivacyComponent', () => {
  const create = (language = 'en'): HTMLElement => {
    TestBed.configureTestingModule({
      imports: [PrivacyComponent],
      providers: [
        provideRouter([]),
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use(language);
    const fixture = TestBed.createComponent(PrivacyComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  afterEach(() => TestBed.resetTestingModule());

  it('shows the privacy statement with every section', () => {
    const host = create('de');

    expect(host.querySelector('h1')?.textContent).toContain('Datenschutzerklärung');
    expect(host.querySelectorAll('h2').length).toBe(9);
    expect(host.textContent).not.toContain('privacy.');
  });

  it('says that the mail processing replaces known names for a cloud model and which names stay readable', () => {
    const text = create().textContent;
    expect(text).toContain('For a cloud model Auditus replaces the names it knows');
    expect(text).toContain('a name that appears only inside the text of a message stays readable');
  });

  it.each([
    ['#privacy-imprint-link', '/imprint'],
    ['#privacy-back-link', '/'],
  ])('links %s to %s inside the app', (selector, path) => {
    const link = create().querySelector(selector) as HTMLAnchorElement;

    expect(link.getAttribute('href')).toBe(path);
    expect(link.getAttribute('target')).toBeNull();
  });
});
