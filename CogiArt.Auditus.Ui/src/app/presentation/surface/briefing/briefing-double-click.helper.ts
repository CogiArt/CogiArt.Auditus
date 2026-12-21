// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

const INTERACTIVE_SELECTOR = 'button, a, input, select, textarea, [role="button"]';

/**
 * Decides whether a double click on the briefing banner or panel hit a free spot, and if so clears the text selection the double click made.
 * A double click on a button, link or field (or on anything inside one) is not a free spot and changes nothing.
 * @param event - The double click
 * @param document - The document whose text selection is cleared
 * @returns True when the double click hit a free spot
 */
export function takeFreeAreaDoubleClick(event: MouseEvent, document: Document): boolean {
  if (event.target instanceof Element && event.target.closest(INTERACTIVE_SELECTOR) !== null) return false;
  document.getSelection()?.removeAllRanges();
  return true;
}
