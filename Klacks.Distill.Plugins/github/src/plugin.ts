// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * GitHub channel plugin: reads the notifications of the signed-in GitHub user that are addressed to the owner (a mention, a
 * review request, an assignment, new activity on a thread the owner started), with a personal access token (classic) and GET
 * requests only. Nothing is ever marked as read. `check` asks who the token belongs to, `read` lists the notification threads
 * updated since the state, `readOne` reads one thread again. The state is the newest `updated_at` seen.
 * @param ctx - What the host hands in; see types/distill-plugin.d.ts
 */
import type { CheckCtx, CheckResult, JsonValue, Message, MessageKind, ReadCtx, ReadResult, UtcTimestamp } from '../types/distill-plugin';

const ROUTE_ME = 'me';
const ROUTE_NOTIFICATIONS = 'notifications';
const ROUTE_THREAD = 'thread';
const STATUS_OK = 200;
const STATUS_NOT_FOUND = 404;
const PAGE_SIZE = 50;
const MAX_PAGES = 20;
const MAX_TEXT_CHARS = 500;
const NOTE_BAD_THREAD = 'badThread';
const NOTE_TRUNCATED = 'truncated';
const THREAD_ID_PATTERN = /^[0-9]{1,20}$/u;
const REPOSITORY_PATTERN = /^[A-Za-z0-9._-]{1,100}\/[A-Za-z0-9._-]{1,100}$/u;
const TIMESTAMP_PATTERN = /^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}Z$/u;
const REASON_KINDS: Readonly<Record<string, MessageKind>> = {
  mention: 'mention',
  review_requested: 'direct',
  assign: 'direct',
  author: 'reply',
};

type JsonObject = { [key: string]: JsonValue };

/** One notification thread as the plugin reads it, every value re-validated. */
interface Thread {
  readonly id: string;
  readonly reason: string;
  readonly updatedAt: UtcTimestamp;
  readonly repository: string;
  readonly subjectType: string;
  readonly title: string;
}

const byTimeThenId = (left: Thread, right: Thread): number => {
  if (left.updatedAt !== right.updatedAt) return left.updatedAt < right.updatedAt ? -1 : 1;
  return left.id.length - right.id.length || (left.id < right.id ? -1 : left.id > right.id ? 1 : 0);
};

const asObject = (value: JsonValue | undefined): JsonObject | null =>
  value !== null && typeof value === 'object' && !Array.isArray(value) ? value : null;

const asText = (value: JsonValue | undefined): string | null => (typeof value === 'string' && value.length > 0 ? value : null);

const parseThread = (json: JsonValue): Thread | null => {
  const entry = asObject(json);
  const rawId = entry?.['id'];
  const id = typeof rawId === 'number' ? String(rawId) : asText(rawId);
  const subject = asObject(entry?.['subject']);
  const repository = asText(asObject(entry?.['repository'])?.['full_name']);
  const reason = asText(entry?.['reason']);
  const updatedAt = asText(entry?.['updated_at']);
  const title = asText(subject?.['title']);
  const subjectType = asText(subject?.['type']);
  if (
    id === null || !THREAD_ID_PATTERN.test(id) || reason === null || updatedAt === null || !TIMESTAMP_PATTERN.test(updatedAt)
    || repository === null || !REPOSITORY_PATTERN.test(repository) || title === null || subjectType === null
  ) {
    return null;
  }
  return { id, reason, updatedAt, repository, subjectType, title: title.slice(0, MAX_TEXT_CHARS) };
};

const toMessage = (thread: Thread, now: UtcTimestamp): Message | null => {
  const kind = REASON_KINDS[thread.reason];
  if (kind === undefined) return null;
  return {
    id: thread.updatedAt,
    conversation: thread.id,
    kind,
    senderName: thread.repository,
    senderAddress: thread.repository,
    text: `${thread.subjectType} in ${thread.repository}: ${thread.title}`,
    createdUtc: thread.updatedAt > now ? now : thread.updatedAt,
    isBot: false,
  };
};

export function check(ctx: CheckCtx): CheckResult | null {
  const answer = ctx.call(ROUTE_ME);
  if (answer.status !== STATUS_OK) throw new Error(`user: unexpected status ${answer.status}`);
  const me = asObject(answer.json);
  const login = asText(me?.['login']);
  const rawId = me?.['id'];
  return login === null || typeof rawId !== 'number' ? null : { userId: String(rawId), userName: login };
}

export function read(ctx: ReadCtx): ReadResult {
  const since = ctx.state ?? ctx.sinceUtc;
  const threads: Thread[] = [];
  let newest: UtcTimestamp | null = ctx.state;
  let reachedEnd = false;
  for (let page = 1; page <= MAX_PAGES && !reachedEnd; page += 1) {
    const answer = ctx.call(ROUTE_NOTIFICATIONS, { query: { all: true, since, per_page: PAGE_SIZE, page } });
    if (answer.status !== STATUS_OK || !Array.isArray(answer.json)) throw new Error(`notifications: unexpected answer (status ${answer.status})`);
    for (const entry of answer.json) {
      const thread = parseThread(entry);
      if (thread === null) {
        ctx.note(NOTE_BAD_THREAD);
        continue;
      }
      if (thread.updatedAt <= since) continue;
      threads.push(thread);
      if (newest === null || thread.updatedAt > newest) newest = thread.updatedAt;
    }
    reachedEnd = answer.json.length < PAGE_SIZE;
  }
  if (!reachedEnd) ctx.note(NOTE_TRUNCATED);

  const ordered = threads.sort(byTimeThenId);
  const messages = ordered.map((thread) => toMessage(thread, ctx.nowUtc)).filter((message): message is Message => message !== null);
  if (messages.length <= ctx.maxMessages) return { messages, state: newest, complete: reachedEnd };
  const kept = messages.slice(0, ctx.maxMessages);
  return { messages: kept, state: kept.at(-1)?.createdUtc ?? newest, complete: false };
}

export function readOne(ctx: ReadCtx, id: string, conversation: string | null): Message | null {
  if (conversation === null || !THREAD_ID_PATTERN.test(conversation) || !TIMESTAMP_PATTERN.test(id)) throw new Error('malformed reference');
  const answer = ctx.call(ROUTE_THREAD, { path: { id: conversation } });
  if (answer.status === STATUS_NOT_FOUND) return null;
  if (answer.status !== STATUS_OK) throw new Error(`thread: unexpected status ${answer.status}`);
  const thread = parseThread(answer.json);
  if (thread === null) throw new Error('thread: unreadable answer');
  return toMessage({ ...thread, updatedAt: id }, ctx.nowUtc);
}
