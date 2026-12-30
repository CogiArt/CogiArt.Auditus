// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Matches the address of one note, notes/<identifier>, and nothing else: no further segment, no parameters on a segment and no
 * other form of the identifier. Everything else falls through to the next routes.
 * @param segments - The segments of the address that are left to match
 */
import { UrlMatcher } from '@angular/router';
import { AppPaths } from '../../../../domain/constants/app-paths.constants';
import { NOTE_LINK_ID_PARAMETER, NOTE_LINK_ID_PATTERN } from '../../../../domain/constants/note-link.constants';

const SEGMENT_COUNT = 2;

export const noteLinkMatcher: UrlMatcher = (segments) => {
  if (segments.length !== SEGMENT_COUNT || segments.some((segment) => Object.keys(segment.parameters).length > 0)) return null;
  const [page, id] = segments;
  if (page.path !== AppPaths.NOTES || !NOTE_LINK_ID_PATTERN.test(id.path)) return null;
  return { consumed: segments, posParams: { [NOTE_LINK_ID_PARAMETER]: id } };
};
