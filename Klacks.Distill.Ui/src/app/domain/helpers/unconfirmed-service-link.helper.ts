// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The browser-side check of the neutral service link of an unconfirmed service mail: a mailbox mail whose sender domain only
 * claims a recognised service while no verdict proved or refuted it. It gives the address the API sent in
 * unconfirmedServiceEntryUrl, as the check normalises it, only when the mail has no service verdict at all (never a verified or a
 * forged mail), the API named the service, and the address is an absolute https address on exactly the entry host of that service
 * in the own table; otherwise null. The link is a second command after the mail control and never carries a vault login.
 * @param note - The note from the list
 */
import { SERVICE_ENTRY_HOSTS } from '../constants/service-entry-hosts.constants';
import { NoteListItem } from '../models/notes/note-list-item.interface';
import { safeHttpsUrl } from './safe-https-url.helper';

export function unconfirmedServiceLink(note: NoteListItem): string | null {
  const { unconfirmedServiceKey, unconfirmedServiceName, unconfirmedServiceEntryUrl } = note;
  if ((note.serviceAuthenticity ?? null) !== null || !unconfirmedServiceName) return null;
  if (typeof unconfirmedServiceKey !== 'string' || typeof unconfirmedServiceEntryUrl !== 'string') return null;
  const host = SERVICE_ENTRY_HOSTS.get(unconfirmedServiceKey);
  return host === undefined ? null : safeHttpsUrl(unconfirmedServiceEntryUrl, [host]);
}
