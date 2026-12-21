// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Example channel plugin: reads the messages that an Example Inbox server holds for the owner.
 * `check` asks who the token belongs to, `read` fetches the messages newer than the state, `readOne` fetches one stored message
 * again. The state is the creation time of the newest message handed on.
 * @param ctx - What the host hands in; see types/auditus-plugin.d.ts
 */
import type { CheckCtx, CheckResult, JsonValue, Message, ReadCtx, ReadResult, UtcTimestamp } from '../types/auditus-plugin';

const ROUTE_ME = 'me';
const ROUTE_MESSAGES = 'messages';
const ROUTE_MESSAGE = 'message';
const STATUS_OK = 200;
const STATUS_FORBIDDEN = 403;
const STATUS_NOT_FOUND = 404;
const PAGE_SIZE = 50;
const NOTE_BAD_ITEM = 'badItem';

type JsonObject = { [key: string]: JsonValue };

const asObject = (value: JsonValue | undefined): JsonObject | null =>
  value !== null && typeof value === 'object' && !Array.isArray(value) ? value : null;

const asText = (value: JsonValue | undefined): string | null => (typeof value === 'string' && value.length > 0 ? value : null);

const compareText = (left: string, right: string): number => (left < right ? -1 : left > right ? 1 : 0);

const clamp = (time: UtcTimestamp, now: UtcTimestamp): UtcTimestamp => (time > now ? now : time);

const toMessage = (ctx: ReadCtx, item: JsonValue): Message | null => {
  const entry = asObject(item);
  const from = asObject(entry?.['from']);
  const id = asText(entry?.['id']);
  const thread = asText(entry?.['thread']);
  const name = asText(from?.['name']);
  const address = asText(from?.['address']);
  const created = asText(entry?.['createdAt']);
  if (id === null || name === null || address === null || created === null) {
    ctx.note(NOTE_BAD_ITEM);
    return null;
  }
  return {
    id,
    ...(thread === null ? {} : { conversation: thread }),
    kind: 'direct',
    senderName: name,
    senderAddress: address,
    text: auditus.htmlToText(asText(entry?.['html']) ?? ''),
    createdUtc: clamp(created, ctx.nowUtc),
    isBot: from?.['bot'] === true,
  };
};

export function check(ctx: CheckCtx): CheckResult | null {
  const answer = ctx.call(ROUTE_ME);
  if (answer.status === STATUS_FORBIDDEN) return null;
  if (answer.status !== STATUS_OK) throw new Error(`unexpected status ${answer.status}`);
  const me = asObject(answer.json);
  const id = asText(me?.['id']);
  const name = asText(me?.['name']);
  return id === null || name === null ? null : { userId: id, userName: name };
}

export function read(ctx: ReadCtx): ReadResult {
  const limit = Math.min(ctx.maxMessages, PAGE_SIZE);
  const since = ctx.state ?? ctx.sinceUtc;
  const answer = ctx.call(ROUTE_MESSAGES, { query: { since, limit } });
  if (answer.status !== STATUS_OK) throw new Error(`unexpected status ${answer.status}`);
  const items = asObject(answer.json)?.['items'];
  const list = Array.isArray(items) ? items : [];
  const messages = list
    .map((item) => toMessage(ctx, item))
    .filter((message): message is Message => message !== null && message.createdUtc > since)
    .sort((left, right) => compareText(left.createdUtc, right.createdUtc));
  const newest = messages.at(-1)?.createdUtc ?? ctx.state;
  return { messages, state: newest, complete: list.length < limit };
}

export function readOne(ctx: ReadCtx, id: string, _conversation: string | null): Message | null {
  const answer = ctx.call(ROUTE_MESSAGE, { path: { id } });
  if (answer.status === STATUS_NOT_FOUND) return null;
  if (answer.status !== STATUS_OK) throw new Error(`unexpected status ${answer.status}`);
  return toMessage(ctx, answer.json);
}
