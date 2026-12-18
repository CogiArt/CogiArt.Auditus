// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Distill's configuration of the Klacks.Common library, shared by the composition root and the unit tests so both run the library
 * the same way: browser keys under the prefix distill., texts naming the app "Distill", the four core languages with English as the
 * fallback, and failures shown as error toasts.
 */
import { KlacksCommonConfig } from '@klacks/common/core';
import { DISTILL_APP_NAME, DISTILL_STORAGE_PREFIX } from './domain/constants/klacks-common.constants';
import { CORE_LANGUAGES, DEFAULT_LANGUAGE } from './domain/constants/ui-languages.constants';
import { ToastKcNotifier } from './presentation/toast/toast-kc-notifier';

export const DISTILL_KLACKS_COMMON_CONFIG: KlacksCommonConfig = {
  storagePrefix: DISTILL_STORAGE_PREFIX,
  appName: DISTILL_APP_NAME,
  supportedLanguages: CORE_LANGUAGES,
  fallbackLanguage: DEFAULT_LANGUAGE,
  notifier: ToastKcNotifier,
};
