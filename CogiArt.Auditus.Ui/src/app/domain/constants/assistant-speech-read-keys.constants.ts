// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The keys and options under which the assistant voice reads its texts through the voice of CogiArt.Common. The greeting has one fixed
 * key, an explanation and a line of the thread carry their id behind a prefix; the prefixes cannot overlap, so the key being read
 * names exactly one kind of text. A greeting and an explanation do not end when an answer begins; the explanation needs only a ready
 * voice, the greeting and a line of the thread need the switch for spoken replies as well.
 */
export const GREETING_READ_KEY = 'greeting';
export const EXPLANATION_READ_KEY_PREFIX = 'explanation:';
export const MESSAGE_READ_KEY_PREFIX = 'message:';

export const GREETING_READ_OPTIONS = { needsSpokenReplies: true, endsWhenAnswerBegins: false } as const;
export const EXPLANATION_READ_OPTIONS = { needsSpokenReplies: false, endsWhenAnswerBegins: false } as const;
export const MESSAGE_READ_OPTIONS = { needsSpokenReplies: true, endsWhenAnswerBegins: true } as const;