// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Providers every unit test gets (angular.json, test option providersFile): the Klacks.Common library with the configuration the
 * app uses (DISTILL_KLACKS_COMMON_CONFIG), so a component that shows an explanation, the appearance card or the theme and language
 * services can be created in any spec. The language hook of the notification messages is left out; a spec that needs it provides it.
 */
import { EnvironmentProviders } from '@angular/core';
import { provideKlacksCommon } from '@klacks/common/core';
import { DISTILL_KLACKS_COMMON_CONFIG } from './app/klacks-common.config';

const testProviders: EnvironmentProviders[] = [provideKlacksCommon(DISTILL_KLACKS_COMMON_CONFIG)];

export default testProviders;
