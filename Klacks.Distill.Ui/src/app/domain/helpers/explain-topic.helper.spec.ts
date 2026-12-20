// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { EXPLAIN_TOPICS } from '../constants/explain-topics.constants';
import { isExplainTopic } from './explain-topic.helper';

describe('isExplainTopic', () => {
  it('accepts every topic of the explain icon', () => {
    for (const topic of Object.keys(EXPLAIN_TOPICS)) {
      expect(isExplainTopic(topic)).toBe(true);
    }
  });

  it('accepts the topics the library asks for in its speech cards', () => {
    for (const topic of ['microphone', 'speech-models', 'speech-cleanup', 'speech-name-list', 'spoken-replies']) {
      expect(isExplainTopic(topic)).toBe(true);
    }
  });

  it('refuses null, an unknown name and a name of the object prototype', () => {
    expect(isExplainTopic(null)).toBe(false);
    expect(isExplainTopic('unknown-topic')).toBe(false);
    expect(isExplainTopic('constructor')).toBe(false);
    expect(isExplainTopic('')).toBe(false);
  });
});
