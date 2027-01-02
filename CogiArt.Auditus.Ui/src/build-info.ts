// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Build identity compiled into this bundle, as in the sister product. The committed values mark a development build: its
 * language files are fetched with ?v=dev, so a swapped one still needs Ctrl+F5. The build of a release (deploy/build-release.sh,
 * deploy/windows/build-windows-bundle.ps1) replaces this file with its version and its commit as the build key.
 */
import { DEV_BUILD_KEY } from './app/domain/constants/build-info.constants';
import { BuildInfo } from './app/domain/models/build/build-info.interface';

export const BUILD_INFO_VALUE: BuildInfo = {
  version: '0.0.0',
  buildKey: DEV_BUILD_KEY,
};
