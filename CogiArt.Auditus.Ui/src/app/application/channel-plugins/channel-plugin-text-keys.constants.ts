// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n keys of the channel plugins: the fixed refusal reasons of a preview or an install (the API sends only these codes, never a
 * text of the plugin; an unknown code gets the general refusal), the texts of the HTTP answers of each call, and the account errors
 * and connection test answers of a plugin account. A 404 on replacing a secret means the account is gone or its plugin was removed or
 * switched off; the API does not tell which, so the text holds for both.
 */
import { HttpStatus } from '../../domain/constants/http-status.constants';

export const PLUGIN_REFUSAL_FALLBACK_KEY = 'channel-plugins.refusal.unknown';

export const PLUGIN_REFUSAL_KEYS: Readonly<Record<string, string>> = {
  notZip: 'channel-plugins.refusal.not-zip',
  tooLarge: 'channel-plugins.refusal.too-large',
  tooManyEntries: 'channel-plugins.refusal.too-many-entries',
  unsafeEntry: 'channel-plugins.refusal.unsafe-entry',
  unknownEntry: 'channel-plugins.refusal.unknown-entry',
  manifestMissing: 'channel-plugins.refusal.manifest-missing',
  manifestInvalid: 'channel-plugins.refusal.manifest-invalid',
  scriptMissing: 'channel-plugins.refusal.script-missing',
  scriptTooLarge: 'channel-plugins.refusal.script-too-large',
  formatUnsupported: 'channel-plugins.refusal.format-unsupported',
  typeLanguage: 'channel-plugins.refusal.type-language',
  typeUnknown: 'channel-plugins.refusal.type-unknown',
  apiTooNew: 'channel-plugins.refusal.api-too-new',
  invalidId: 'channel-plugins.refusal.invalid-id',
  invalidVersion: 'channel-plugins.refusal.invalid-version',
  invalidText: 'channel-plugins.refusal.invalid-text',
  invalidField: 'channel-plugins.refusal.invalid-field',
  invalidRoute: 'channel-plugins.refusal.invalid-route',
  invalidHost: 'channel-plugins.refusal.invalid-host',
  invalidAuth: 'channel-plugins.refusal.invalid-auth',
  invalidOpenLink: 'channel-plugins.refusal.invalid-open-link',
  invalidTranslation: 'channel-plugins.refusal.invalid-translation',
  signatureInvalid: 'channel-plugins.refusal.signature-invalid',
  fieldInUse: 'channel-plugins.refusal.field-in-use',
  hashMismatch: 'channel-plugins.refusal.hash-mismatch',
  scriptInvalid: 'channel-plugins.refusal.script-invalid',
};

export const PLUGIN_GONE_KEY = 'channel-plugins.error.gone';

export const PLUGIN_INSTALL_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.PAYLOAD_TOO_LARGE]: 'channel-plugins.refusal.too-large',
  [HttpStatus.UNSUPPORTED_MEDIA_TYPE]: 'channel-plugins.refusal.not-zip',
};

export const PLUGIN_INSTALL_CONFIRM_KEY = 'channel-plugins.error.forbidden';

export const PLUGIN_INSTALLED_CHANGED_KEY = 'channel-plugins.error.installed-changed';

export const PLUGIN_ENABLED_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.NOT_FOUND]: PLUGIN_GONE_KEY,
  [HttpStatus.FORBIDDEN]: 'channel-plugins.error.forbidden',
};

export const PLUGIN_DELETE_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.NOT_FOUND]: PLUGIN_GONE_KEY,
  [HttpStatus.FORBIDDEN]: 'channel-plugins.error.forbidden',
};

export const PLUGIN_DELETE_IN_USE_KEY = 'channel-plugins.error.in-use';

export const PLUGIN_ACCOUNT_FIELD_REFUSED_KEY = 'channel-plugins.account.error.field';

export const PLUGIN_ACCOUNT_CREATE_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'channel-plugins.account.error.invalid',
  [HttpStatus.NOT_FOUND]: 'channel-plugins.account.error.plugin-missing',
  [HttpStatus.CONFLICT]: 'channel-plugins.account.error.exists',
  [HttpStatus.FAILED_DEPENDENCY]: 'channel-plugins.account.error.refused',
  [HttpStatus.TOO_MANY_REQUESTS]: 'channel-plugins.account.error.rate-limited',
  [HttpStatus.BAD_GATEWAY]: 'channel-plugins.account.error.unavailable',
  [HttpStatus.PAYLOAD_TOO_LARGE]: 'channel-plugins.account.error.invalid',
};

export const PLUGIN_ACCOUNT_RENEW_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'channel-plugins.account.error.invalid',
  [HttpStatus.NOT_FOUND]: 'channel-plugins.account.error.renew-gone',
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'channel-plugins.account.error.other-user',
  [HttpStatus.PAYLOAD_TOO_LARGE]: 'channel-plugins.account.error.invalid',
  [HttpStatus.FAILED_DEPENDENCY]: 'channel-plugins.account.error.refused',
  [HttpStatus.TOO_MANY_REQUESTS]: 'channel-plugins.account.error.rate-limited',
  [HttpStatus.BAD_GATEWAY]: 'channel-plugins.account.error.unavailable',
};
