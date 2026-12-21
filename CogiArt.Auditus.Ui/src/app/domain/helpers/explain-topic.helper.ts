// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether a topic name from outside (for example from an explanation of the CogiArt.Common library) is a topic of the explain icon.
 * @param value - The topic name; null where no topic fits
 */
import { EXPLAIN_TOPICS } from '../constants/explain-topics.constants';
import { ExplainTopic } from '../models/assistant/explain-topic.type';

const KNOWN_TOPICS: ReadonlySet<string> = new Set(Object.keys(EXPLAIN_TOPICS));

export function isExplainTopic(value: string | null): value is ExplainTopic {
  return value !== null && KNOWN_TOPICS.has(value);
}
