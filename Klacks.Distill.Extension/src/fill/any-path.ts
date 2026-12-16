// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The value of a fill request's only path that lets the fill run on any path of the expected origin. It is an empty text rather than
 * null because Chromium drops null properties from the arguments of an injected function; the in-page code keeps its own copy.
 */
export const ANY_PATH = '';
