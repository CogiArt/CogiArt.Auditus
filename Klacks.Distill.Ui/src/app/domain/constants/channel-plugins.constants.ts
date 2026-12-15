// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Fixed values of the channel plugins: the media type of a package, the file types the file picker offers, the largest package
 * Distill accepts (checked before sending, the API checks again), the query parameter that names the UI language for the texts a
 * plugin delivers, the longest value of a plugin field when the plugin names no limit, and the prefix of the hidden user name next
 * to a plugin secret.
 */
export const PLUGIN_PACKAGE_MEDIA_TYPE = 'application/zip';
export const PLUGIN_PACKAGE_ACCEPT = '.zip,application/zip';
export const PLUGIN_PACKAGE_MAX_BYTES = 524288;
export const PLUGIN_LANGUAGE_PARAMETER = 'language';
export const PLUGIN_SHA256_PARAMETER = 'sha256';
export const PLUGIN_FIELD_DEFAULT_MAX_LENGTH = 500;
export const PLUGIN_POST_METHOD = 'POST';
