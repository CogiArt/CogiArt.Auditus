// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { readFileSync } from 'fs';
import { dirname, resolve } from 'path';
import { fileURLToPath } from 'url';
import { IconLogoComponent } from './icon-logo.component';

const EAR_ICON_FILE = resolve(
  dirname(fileURLToPath(import.meta.url)),
  '../../../../../common/CogiArt.Common/CogiArt.Common.Ui/src/bar/icons/kc-icon-ear.component.ts',
);

describe('IconLogoComponent', () => {
  function render(): SVGElement {
    const fixture = TestBed.createComponent(IconLogoComponent);
    fixture.detectChanges();
    return fixture.nativeElement.querySelector('svg') as SVGElement;
  }

  it("draws exactly the ear of the owner's role icon inside the ring", () => {
    const earPaths = [...readFileSync(EAR_ICON_FILE, 'utf-8').matchAll(/\sd="([^"]+)"/g)].map((match) => match[1]);
    const svg = render();

    expect(earPaths).toHaveLength(2);
    expect(svg.querySelector('circle.logo-ring')).not.toBeNull();
    expect([...svg.querySelectorAll('path')].map((path) => path.getAttribute('d'))).toEqual(earPaths);
  });

  it('strokes the ear without a fill, centred in the box, and is decorative', () => {
    const svg = render();
    const ear = svg.querySelector('g.logo-mark');

    expect(ear?.getAttribute('fill')).toBe('none');
    expect(ear?.getAttribute('stroke-linecap')).toBe('round');
    expect(ear?.getAttribute('transform')).toMatch(/^translate\(12 12\) scale\([\d.]+\) translate\(-12 -12\)$/);
    expect(svg.getAttribute('aria-hidden')).toBe('true');
  });
});
