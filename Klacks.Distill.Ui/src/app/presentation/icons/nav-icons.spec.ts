// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { IconNotesComponent } from './icon-notes.component';
import { IconTrayComponent } from './icon-tray.component';
import { IconRefreshComponent } from './icon-refresh.component';
import { IconSettingComponent } from './icon-setting.component';
import { IconUserComponent } from './icon-user.component';
import { NavIcon } from './nav-icon.interface';

const SELECTED_CLASS = 'nav-icon-selected';

const ICONS: readonly (readonly [string, Type<NavIcon>])[] = [
  ['user', IconUserComponent],
  ['notes', IconNotesComponent],
  ['tray', IconTrayComponent],
  ['setting', IconSettingComponent],
  ['refresh', IconRefreshComponent],
];

describe('nav icons', () => {
  const create = (icon: Type<NavIcon>) => {
    TestBed.configureTestingModule({ imports: [icon] });
    const fixture = TestBed.createComponent(icon);
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    return { fixture, host, svg: host.querySelector('svg') };
  };

  it.each(ICONS)('%s: drawn, hidden from screen readers, standard colour, selection colour while its page is open', (_name, icon) => {
    const { fixture, host, svg } = create(icon);

    expect(svg?.querySelector('path, rect, polyline')).not.toBeNull();
    expect(svg?.getAttribute('aria-hidden')).toBe('true');
    expect(svg?.getAttribute('style')).toBeNull();
    expect(host.classList.contains(SELECTED_CLASS)).toBe(false);

    fixture.componentRef.setInput('selected', true);
    fixture.detectChanges();
    expect(host.classList.contains(SELECTED_CLASS)).toBe(true);

    fixture.componentRef.setInput('selected', false);
    fixture.detectChanges();
    expect(host.classList.contains(SELECTED_CLASS)).toBe(false);
  });

  it('draws the user icon at 24 pixels unless a size is given', () => {
    const { fixture, svg } = create(IconUserComponent);
    expect([svg?.getAttribute('width'), svg?.getAttribute('height')]).toEqual(['24', '24']);

    fixture.componentRef.setInput('size', 96);
    fixture.detectChanges();

    expect([svg?.getAttribute('width'), svg?.getAttribute('height')]).toEqual(['96', '96']);
  });

  it('keeps the two tones of the sister product: the user icon has a pale head and a full body', () => {
    const { svg } = create(IconUserComponent);

    expect(Array.from(svg?.querySelectorAll('path') ?? []).map((path) => path.getAttribute('opacity'))).toEqual(['0.3', null]);
  });
});
