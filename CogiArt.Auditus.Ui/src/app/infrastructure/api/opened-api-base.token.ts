// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { InjectionToken } from '@angular/core';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';

/** Where the API is for a request that does not go through HttpClient; the app config names it. */
export const OPENED_API_BASE = new InjectionToken<string>('OPENED_API_BASE', { providedIn: 'root', factory: () => ApiRoutes.PREFIX });
