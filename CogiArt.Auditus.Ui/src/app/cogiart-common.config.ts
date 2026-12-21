// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Auditus' configuration of the CogiArt.Common library, shared by the composition root and the unit tests so both run the library
 * the same way: browser keys under the prefix auditus., texts naming the app "Auditus", the four core languages with English as the
 * fallback, and failures shown as error toasts. A failure of the recovery way (RecoveryWayHandledError: the recovery-way interceptor has
 * already shown its own toast for an announced or restricted change) counts as handled by Auditus, so the library adds no second
 * message for it. The voice keeps the pseudonym tokens of the server (NAME, MAIL, TEL, URL, IBAN, AHV, REF followed by digits) together
 * when it reads a text aloud (spokenTokenPrefixes). The explanations of the library carry Auditus' speaker and explain icon
 * (explanationExtras: ExplanationExtrasComponent).
 */
import { CogiArtCommonConfig } from '@cogiart/common/core';
import { RecoveryWayHandledError } from './domain/errors/recovery-way-handled.error';
import { AUDITUS_APP_NAME, AUDITUS_SPOKEN_TOKEN_PREFIXES, AUDITUS_STORAGE_PREFIX } from './domain/constants/cogiart-common.constants';
import { CORE_LANGUAGES, DEFAULT_LANGUAGE } from './domain/constants/ui-languages.constants';
import { ExplanationExtrasComponent } from './presentation/shared/explanation/explanation-extras.component';
import { ToastKcNotifier } from './presentation/toast/toast-kc-notifier';

export const AUDITUS_COGIART_COMMON_CONFIG: CogiArtCommonConfig = {
  storagePrefix: AUDITUS_STORAGE_PREFIX,
  appName: AUDITUS_APP_NAME,
  supportedLanguages: CORE_LANGUAGES,
  fallbackLanguage: DEFAULT_LANGUAGE,
  notifier: ToastKcNotifier,
  explanationExtras: ExplanationExtrasComponent,
  spokenTokenPrefixes: AUDITUS_SPOKEN_TOKEN_PREFIXES,
  errorHandledByApp: (error: unknown) => error instanceof RecoveryWayHandledError,
};
