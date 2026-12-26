// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The origin Auditus itself is served from: inside a page of several apps the one that page names for Auditus (null when it names
 * none), else the one of this window. To be called where inject() works.
 */
import { DOCUMENT } from '@angular/common';
import { inject } from '@angular/core';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame';
import { WEB_PROTOCOLS } from './own-page-only.constants';

export function injectOwnOrigin(): string | null {
  const outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  const document = inject(DOCUMENT);
  if (outside === null) return document.location.origin;
  const address = outside.ownAddress;
  if (address === undefined || !URL.canParse(address)) return null;
  const url = new URL(address);
  return WEB_PROTOCOLS.includes(url.protocol) ? url.origin : null;
}
