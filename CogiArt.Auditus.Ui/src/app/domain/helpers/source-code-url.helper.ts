// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Builds the source code link offered under AGPL-3.0 section 13: a release build links to exactly the commit it was
 * built from (its build key), a development build names none and links to the repository itself.
 * @param repositoryUrl - Public repository URL without trailing slash
 * @param buildInfo - Build identity of the running bundle
 */
import { DEV_BUILD_KEY } from '../constants/build-info.constants';
import { SOURCE_CODE_TREE_PATH } from '../constants/source-code.constants';
import { BuildInfo } from '../models/build/build-info.interface';

export function toSourceCodeUrl(repositoryUrl: string, buildInfo: BuildInfo): string {
  if (buildInfo.buildKey === DEV_BUILD_KEY) return repositoryUrl;
  return `${repositoryUrl}${SOURCE_CODE_TREE_PATH}${buildInfo.buildKey}`;
}
