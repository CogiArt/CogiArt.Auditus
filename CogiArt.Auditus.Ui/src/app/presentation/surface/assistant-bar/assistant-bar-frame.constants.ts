// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The selector comes from the DOM of the shared bar: a spec that fails on it means the shared bar renamed the class.
 * What the assistant bar needs to know about the shared bar frame it sits in: its role (the assistant listens, so the edge is
 * turquoise and the icon an ear) and the selector of the frame's microphone button, which the specs use to find it.
 */
import { KcBarRole } from '@cogiart/common/bar';

export const ASSISTANT_BAR_ROLE = KcBarRole.LISTEN;
export const ASSISTANT_BAR_MICROPHONE_SELECTOR = '.kc-bar-microphone';

/** The keys by which a bar drawn by another page says which of the handed-over buttons was used. */
export const ASSISTANT_BAR_COMMANDS = { original: 'insert-original', silence: 'speech-stop' } as const;
