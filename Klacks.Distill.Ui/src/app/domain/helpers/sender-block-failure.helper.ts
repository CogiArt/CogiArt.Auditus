// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the answer to a stored hidden sender (how many narrower rules it took over; anything that is no positive whole number counts
 * as none) and a refused write of a hidden sender (a rule of the sender blocklist) into the texts the card or the dialog shows. A 400 is
 * told apart by the field the API names in the "errors" of its problem details (only the field name is read, never a text):
 * SubjectPhrase means the same rule already exists (shown at the field), Sender that a typed-in sender is no valid address or domain
 * (shown at the field), CoveredBy that a broader rule already covers it (the rule is read from the extension "coveringRule" when its
 * shape is valid), MessageRefId that the note is no mail with a usable, genuine sender address, WholeDomain that the sender is of a
 * recognised service, whose domain may not be hidden as a whole; a 400 that names none of them gets the generic text. 409 means the list is full, 404 that the note or the
 * rule no longer exists (the caller names which text), 403 that a session signed in with a recovery code may not hide mail,
 * status 0 that Distill does not answer, any other status the generic text. A 401 gives no text and marks the session as ended,
 * because the session interceptor opens the sign-in page.
 * @param saved - The body of a write that worked, of unknown shape
 * @param status - HTTP status, 0 when the API was not reachable
 * @param body - The error body the HttpClient gave, of unknown shape
 * @param notFoundKey - i18n key of the text for a 404 (the note or the rule is gone)
 */
import { HttpStatus } from '../constants/http-status.constants';
import { SenderBlockErrorKeys } from '../constants/sender-block-error-keys.constants';
import { SenderBlockCoveringRule } from '../models/sender-block/sender-block-covering-rule.interface';
import { SenderBlockScope } from '../models/sender-block/sender-block-scope.type';
import { SenderBlockWriteResult } from '../models/sender-block/sender-block-write-result.interface';
import { errorKeyFor } from './error-key.helper';
import { hasProblemDetailsKey } from './problem-details-key.helper';

const SUBJECT_PHRASE_FIELD = 'SubjectPhrase';
const MESSAGE_REF_ID_FIELD = 'MessageRefId';
const WHOLE_DOMAIN_FIELD = 'WholeDomain';
const SENDER_FIELD = 'Sender';
const COVERED_BY_FIELD = 'CoveredBy';
const COVERING_RULE_EXTENSION = 'coveringRule';
const MERGED_COUNT_FIELD = 'mergedCount';
const SCOPES: readonly SenderBlockScope[] = ['Address', 'Domain'];

export const SENDER_BLOCK_WRITE_OK: SenderBlockWriteResult = {
  subjectErrorKey: null,
  senderErrorKey: null,
  errorKey: null,
  coveringRule: null,
  mergedCount: 0,
  sessionEnded: false,
};

export function senderBlockSaved(saved: unknown): SenderBlockWriteResult {
  const count: unknown = typeof saved === 'object' && saved !== null ? (saved as Record<string, unknown>)[MERGED_COUNT_FIELD] : null;
  return { ...SENDER_BLOCK_WRITE_OK, mergedCount: typeof count === 'number' && Number.isInteger(count) && count > 0 ? count : 0 };
}

export function senderBlockFailure(status: number, body: unknown, notFoundKey: string): SenderBlockWriteResult {
  if (status === HttpStatus.UNAUTHORIZED) return { ...SENDER_BLOCK_WRITE_OK, sessionEnded: true };
  if (status === HttpStatus.BAD_REQUEST) {
    if (hasProblemDetailsKey(body, SUBJECT_PHRASE_FIELD)) return { ...SENDER_BLOCK_WRITE_OK, subjectErrorKey: SenderBlockErrorKeys.TWIN };
    if (hasProblemDetailsKey(body, SENDER_FIELD)) return { ...SENDER_BLOCK_WRITE_OK, senderErrorKey: SenderBlockErrorKeys.SENDER_INVALID };
    if (hasProblemDetailsKey(body, COVERED_BY_FIELD)) {
      return { ...SENDER_BLOCK_WRITE_OK, errorKey: SenderBlockErrorKeys.COVERED, coveringRule: coveringRuleOf(body) };
    }
    if (hasProblemDetailsKey(body, MESSAGE_REF_ID_FIELD)) return { ...SENDER_BLOCK_WRITE_OK, errorKey: SenderBlockErrorKeys.NOT_MAIL };
    if (hasProblemDetailsKey(body, WHOLE_DOMAIN_FIELD)) return { ...SENDER_BLOCK_WRITE_OK, errorKey: SenderBlockErrorKeys.KNOWN_SERVICE_DOMAIN };
  }
  const keys: Readonly<Partial<Record<number, string>>> = {
    [HttpStatus.CONFLICT]: SenderBlockErrorKeys.LIMIT,
    [HttpStatus.NOT_FOUND]: notFoundKey,
    [HttpStatus.FORBIDDEN]: SenderBlockErrorKeys.RESTRICTED,
  };
  return { ...SENDER_BLOCK_WRITE_OK, errorKey: errorKeyFor(status, keys) };
}

function coveringRuleOf(body: unknown): SenderBlockCoveringRule | null {
  if (typeof body !== 'object' || body === null) return null;
  const rule: unknown = (body as Record<string, unknown>)[COVERING_RULE_EXTENSION];
  if (typeof rule !== 'object' || rule === null) return null;
  const { scope, sender, subjectPhrase } = rule as Record<string, unknown>;
  if (!SCOPES.includes(scope as SenderBlockScope) || typeof sender !== 'string') return null;
  if (subjectPhrase !== null && typeof subjectPhrase !== 'string') return null;
  return { scope: scope as SenderBlockScope, sender, subjectPhrase };
}
