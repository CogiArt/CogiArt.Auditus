// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the body of a refused channel plugin request: the fixed reason code of a preview or an install as an i18n key (an unknown or
 * missing code gets the general refusal; the text of a reason is never shown), the number of accounts that keep a plugin from being
 * removed, and the key of the field a plugin account request named.
 * @param error - The error an HttpClient observable emitted
 */
import { HttpErrorResponse } from '@angular/common/http';
import { ChannelPluginRefusalBody } from '../../domain/models/channel-plugins/channel-plugin-refusal-body.interface';
import { PLUGIN_REFUSAL_FALLBACK_KEY, PLUGIN_REFUSAL_KEYS } from './channel-plugin-text-keys.constants';

const bodyOf = (error: unknown): ChannelPluginRefusalBody | null => {
  if (!(error instanceof HttpErrorResponse)) return null;
  const body: unknown = error.error;
  return typeof body === 'object' && body !== null ? (body as ChannelPluginRefusalBody) : null;
};

export function refusalReasonKey(error: unknown): string {
  const reason = bodyOf(error)?.reason;
  return typeof reason === 'string' && Object.hasOwn(PLUGIN_REFUSAL_KEYS, reason) ? PLUGIN_REFUSAL_KEYS[reason] : PLUGIN_REFUSAL_FALLBACK_KEY;
}

export function hasRefusalReason(error: unknown): boolean {
  return typeof bodyOf(error)?.reason === 'string';
}

export function accountsInUse(error: unknown): number | null {
  const accounts = bodyOf(error)?.accounts;
  return typeof accounts === 'number' && Number.isInteger(accounts) && accounts >= 0 ? accounts : null;
}

export function refusedField(error: unknown): string | null {
  const field = bodyOf(error)?.field;
  return typeof field === 'string' && field !== '' ? field : null;
}
