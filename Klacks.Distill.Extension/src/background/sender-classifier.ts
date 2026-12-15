// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Decides who sent a message to the service worker. An extension page is a page of this extension itself (popup, manage page): its
 * origin is exactly the origin of runtime.getURL('') (chrome-extension://<id> in Chromium, moz-extension://<per-install UUID> in Firefox,
 * where the UUID is not the add-on id), never a scheme rebuilt from the id; a base address of another scheme or without a host matches
 * nothing. The
 * Distill page is the top frame of a tab whose origin is exactly the paired Distill origin, port included, because a host permission
 * pattern matches every port of a host. Everything else is unknown and gets no answer: subframes, other origins, other extensions, a
 * sender whose origin and address disagree, and the Distill page once the pairing is gone or refused.
 * @param sender - What the browser reports about the sender (never taken from the message itself)
 * @param pairing - The stored pairing, or null
 * @param runtimeId - The id of this extension
 * @param extensionBaseUrl - What runtime.getURL('') returns, the base address of this extension's own pages
 */
import type { Pairing } from './pairing.interface.js';
import type { SenderKind } from './sender-kind.type.js';

const EXTENSION_PROTOCOLS: readonly string[] = ['chrome-extension:', 'moz-extension:'];

const TOP_FRAME_ID = 0;

function originOfAddress(url: string): string | null {
  try {
    const parsed = new URL(url);
    return `${parsed.protocol}//${parsed.host}`;
  } catch {
    return null;
  }
}

function extensionOriginOf(baseUrl: string): string | null {
  try {
    const parsed = new URL(baseUrl);
    return EXTENSION_PROTOCOLS.includes(parsed.protocol) && parsed.host !== '' ? `${parsed.protocol}//${parsed.host}` : null;
  } catch {
    return null;
  }
}

function senderOrigin(sender: chrome.runtime.MessageSender): string | null {
  const fromAddress = sender.url === undefined ? undefined : originOfAddress(sender.url);
  if (fromAddress === null) return null;
  if (sender.origin === undefined) return fromAddress ?? null;
  return fromAddress === undefined || fromAddress === sender.origin ? sender.origin : null;
}

export function classifySender(
  sender: chrome.runtime.MessageSender,
  pairing: Pairing | null,
  runtimeId: string,
  extensionBaseUrl: string,
): SenderKind {
  if (sender.id !== runtimeId) return 'unknown';
  const origin = senderOrigin(sender);
  if (origin === null) return 'unknown';
  const extensionOrigin = extensionOriginOf(extensionBaseUrl);
  if (extensionOrigin !== null && origin === extensionOrigin) {
    return sender.frameId === undefined || sender.frameId === TOP_FRAME_ID ? 'extension-page' : 'unknown';
  }
  if (pairing === null || pairing.invalid || sender.tab?.id === undefined || sender.frameId !== TOP_FRAME_ID) return 'unknown';
  return origin === pairing.distillOrigin ? 'distill-page' : 'unknown';
}
