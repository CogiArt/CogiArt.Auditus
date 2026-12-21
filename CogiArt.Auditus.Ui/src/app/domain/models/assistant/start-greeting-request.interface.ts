// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { UiLanguage } from '../preferences/ui-language.type';

/**
 * Body of POST /api/assistant/welcome: the interface language. "New since your last visit" is the server's mark of the last look at
 * the briefing, the same one the briefing panel uses, so the browser sends no mark.
 */
export interface StartGreetingRequest {
  readonly language: UiLanguage;
}
