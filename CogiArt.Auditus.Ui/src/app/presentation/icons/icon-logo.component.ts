// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The Auditus logo: the owner's ear (the paths of the library's listening role icon, KcIconEarComponent) in a ring. The ring is
 * painted in the selection colour of the active theme, the ear in its standard icon colour. The ear is scaled about the box centre
 * so that it keeps its distance to the ring. scripts/generate-favicons.mjs reads the two paths from this file.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';

const BOX_CENTRE = 12;
const EAR_SCALE = 0.85;
const EAR_STROKE_WIDTH = 1.5;

@Component({
  selector: 'app-icon-logo',
  template: `<svg
    xmlns="http://www.w3.org/2000/svg"
    viewBox="0 0 24 24"
    width="45"
    height="45"
    aria-hidden="true"
    focusable="false"
  >
    <circle class="logo-ring" cx="12" cy="12" r="10.75" fill="none" stroke-width="2.25" opacity="0.6" />
    <g
      class="logo-mark"
      fill="none"
      stroke-linecap="round"
      stroke-linejoin="round"
      [attr.stroke-width]="earStrokeWidth"
      [attr.transform]="earTransform"
    >
      <path d="M6.5 9.5a5.5 5.5 0 0 1 11 0c0 2.5-1.5 3.9-2.6 5.2-.9 1.1-1.3 2.1-1.5 3.2a2.1 2.1 0 0 1-4.1.1" />
      <path d="M10 9.5a2.3 2.3 0 0 1 4.4 1c0 1.3-.9 2.1-1.6 3-.5.7-.8 1.3-.8 2" />
    </g>
  </svg>`,
  styleUrl: './icon-logo.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class IconLogoComponent {
  protected readonly earStrokeWidth = EAR_STROKE_WIDTH / EAR_SCALE;
  protected readonly earTransform = `translate(${BOX_CENTRE} ${BOX_CENTRE}) scale(${EAR_SCALE}) translate(-${BOX_CENTRE} -${BOX_CENTRE})`;
}
