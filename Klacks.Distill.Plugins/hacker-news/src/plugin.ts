// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Hacker News channel plugin: reads the direct replies of other people to the owner's own stories, comments and polls of the last
 * 15 days, read-only and without any credential, with the same rules as the built-in reader of Distill but within 20 calls a run.
 * `check` looks the user name up, `read` walks the user's recent own items and their new replies and keeps a small state so that
 * the work spreads over several runs, `readOne` reads one stored reply again.
 * @param ctx - What the host hands in; see types/distill-plugin.d.ts
 */
import type { CallResult, CheckCtx, CheckResult, Ctx, JsonValue, Message, ReadCtx, ReadResult, UtcTimestamp } from '../types/distill-plugin';

const ROUTE_USER = 'user';
const ROUTE_ITEM = 'item';
const SETTING_USER = 'user';
const STATUS_OK = 200;
const CALL_BUDGET = 20;
const DISCOVERY_MAX_CALLS = 6;
const DISCOVERY_MAX_ROUNDS = 4;
const DISCOVERY_MIN_CALLS_LEFT = 2;
const REFRESH_MAX_ITEMS = 6;
const REPLIES_PER_ITEM = 8;
const WATCH_DAYS = 15;
const SECONDS_PER_DAY = 86400;
const MILLISECONDS_PER_SECOND = 1000;
const MAX_WATCHED_ITEMS = 30;
const MAX_KIDS_PER_ITEM = 2000;
const MAX_NEW_MESSAGES = 50;
const MAX_HTML_CHARS = 20000;
const MAX_STATE_CHARS = 2000;
const STATE_VERSION = 1;
const WATCHED_FIELDS = 4;
const ISO_SECONDS_LENGTH = 19;
const USER_NAME_PATTERN = /^[A-Za-z0-9_-]{1,32}$/u;
const ITEM_ID_PATTERN = /^[1-9][0-9]{0,14}$/u;
const WATCHED_TYPES: ReadonlySet<string> = new Set(['story', 'comment', 'poll']);
const COMMENT_TYPE = 'comment';
const NOTE_NAME_DROPPED = 'nameDropped';
const NOTE_STATE_RESET = 'stateReset';

type JsonObject = { [key: string]: JsonValue };

/** One Hacker News item as the plugin reads it, every value re-validated. */
interface Item {
  readonly id: number;
  readonly type: string | null;
  readonly by: string | null;
  readonly time: number | null;
  readonly html: string | null;
  readonly parent: number | null;
  readonly kids: readonly number[];
  readonly deleted: boolean;
  readonly dead: boolean;
}

/**
 * One own item under watch: `created` is its time, `mark` the highest reply id handled (every reply id up to it is done),
 * `seen` the run in which all its replies were last handled completely.
 */
interface Watched {
  readonly id: number;
  readonly created: number;
  mark: number;
  seen: number;
}

/**
 * The state between two runs. Every own item with an id above `hi` has been examined once (new submissions are read upwards),
 * every one from `lo` up to `hi` too; below `lo` the walk down the user's history continues until `done`.
 */
interface Cursor {
  run: number;
  hi: number;
  lo: number;
  done: boolean;
  items: Watched[];
}

interface Budget {
  left: number;
}

type Fetched = { readonly gone: true } | { readonly gone: false; readonly item: Item };

const asObject = (value: JsonValue | undefined): JsonObject | null =>
  value !== null && typeof value === 'object' && !Array.isArray(value) ? value : null;

const asId = (value: JsonValue | undefined): number | null =>
  typeof value === 'number' && Number.isSafeInteger(value) && value > 0 ? value : null;

const asText = (value: JsonValue | undefined): string | null => (typeof value === 'string' ? value : null);

const toSeconds = (time: UtcTimestamp): number => Math.floor(Date.parse(time) / MILLISECONDS_PER_SECOND);

const toTimestamp = (seconds: number): UtcTimestamp =>
  `${new Date(seconds * MILLISECONDS_PER_SECOND).toISOString().slice(0, ISO_SECONDS_LENGTH)}Z`;

/** Settings are the source of the owner name: the host keeps the account id only as a hash. */
const ownerOf = (ctx: Ctx): string => {
  const name = (ctx.settings[SETTING_USER] ?? '').trim();
  if (!USER_NAME_PATTERN.test(name)) throw new Error('the setting user is not a valid Hacker News user name');
  return name;
};

const byTimeThenId = (left: Message, right: Message): number => {
  if (left.createdUtc !== right.createdUtc) return left.createdUtc < right.createdUtc ? -1 : 1;
  return Number(left.id) - Number(right.id);
};

const byIdDescending = (left: number, right: number): number => right - left;
const byIdAscending = (left: number, right: number): number => left - right;

const parseItem = (json: JsonValue): Item | null => {
  const entry = asObject(json);
  const id = asId(entry?.['id']);
  if (entry === null || id === null) return null;
  const by = asText(entry['by']);
  const time = entry['time'];
  const text = asText(entry['text']);
  const kids = entry['kids'];
  return {
    id,
    type: asText(entry['type']),
    by: by !== null && USER_NAME_PATTERN.test(by) ? by : null,
    time: typeof time === 'number' && Number.isSafeInteger(time) && time >= 0 ? time : null,
    html: text === null ? null : text.slice(0, MAX_HTML_CHARS),
    parent: asId(entry['parent']),
    kids: Array.isArray(kids)
      ? kids.map(asId).filter((kid): kid is number => kid !== null).slice(0, MAX_KIDS_PER_ITEM)
      : [],
    deleted: entry['deleted'] === true,
    dead: entry['dead'] === true,
  };
};

const fetchItem = (ctx: ReadCtx, budget: Budget, id: number): Fetched => {
  budget.left -= 1;
  const answer: CallResult = ctx.call(ROUTE_ITEM, { path: { id } });
  if (answer.status === STATUS_OK && answer.json === null) return { gone: true };
  if (answer.status !== STATUS_OK) throw new Error(`item ${id}: unexpected status ${answer.status}`);
  const item = parseItem(answer.json);
  if (item === null || item.id !== id) throw new Error(`item ${id}: unreadable answer`);
  return { gone: false, item };
};

const readSubmitted = (ctx: ReadCtx, budget: Budget, owner: string): number[] => {
  budget.left -= 1;
  const answer = ctx.call(ROUTE_USER, { path: { user: owner } });
  const record = asObject(answer.json);
  const submitted = record?.['submitted'];
  if (answer.status !== STATUS_OK || asText(record?.['id']) !== owner || !Array.isArray(submitted)) {
    throw new Error(`user: no usable answer (status ${answer.status})`);
  }
  return [...new Set(submitted.map(asId).filter((id): id is number => id !== null))];
};

const isWatchable = (item: Item, owner: string): boolean =>
  !item.deleted && item.time !== null && item.by === owner && WATCHED_TYPES.has(item.type ?? '');

const isCount = (value: JsonValue | undefined): value is number => typeof value === 'number' && Number.isSafeInteger(value) && value >= 0;

const parseCursor = (state: string | null): Cursor | null => {
  if (state === null) return null;
  try {
    const raw = asObject(JSON.parse(state) as JsonValue);
    const list = raw?.['o'];
    if (raw === null || raw['v'] !== STATE_VERSION || !Array.isArray(list)) return null;
    const run = raw['n'];
    const hi = raw['hi'];
    const lo = raw['lo'];
    if (!isCount(run) || !isCount(hi) || !isCount(lo)) return null;
    const items: Watched[] = [];
    for (const entry of list) {
      if (!Array.isArray(entry) || entry.length !== WATCHED_FIELDS || !entry.every(isCount)) return null;
      const [id, created, mark, seen] = entry as [number, number, number, number];
      items.push({ id, created, mark, seen });
    }
    return { run, hi, lo, done: raw['d'] === 1, items };
  } catch {
    return null;
  }
};

const serializeCursor = (cursor: Cursor): string => {
  const items = [...cursor.items].sort((left, right) => right.id - left.id);
  for (;;) {
    const text = JSON.stringify({
      v: STATE_VERSION, n: cursor.run, hi: cursor.hi, lo: cursor.lo, d: cursor.done ? 1 : 0,
      o: items.map((item) => [item.id, item.created, item.mark, item.seen]),
    });
    if (text.length <= MAX_STATE_CHARS || items.length === 0) return text;
    items.pop();
  }
};

/** A reply to the owner: a live comment by someone else whose parent is the watched item. */
const toReply = (item: Item, parentId: number, owner: string, now: number): Message | 'noise' | 'nameDropped' => {
  if (item.deleted || item.dead || item.type !== COMMENT_TYPE || item.time === null || item.parent !== parentId) return 'noise';
  if (item.by === null) return 'nameDropped';
  if (item.by === owner) return 'noise';
  return {
    id: String(item.id),
    conversation: String(parentId),
    kind: 'reply',
    senderName: item.by,
    senderAddress: item.by,
    text: distill.htmlToText(item.html ?? ''),
    createdUtc: toTimestamp(Math.min(item.time, now)),
    isBot: false,
  };
};

/** Examines new submissions (upwards from `hi`), then walks down the history from `lo`; returns the items found and whether the walk is finished. */
const discover = (
  ctx: ReadCtx, budget: Budget, cursor: Cursor, submitted: readonly number[], owner: string, watchStart: number,
): { found: Array<{ watched: Watched; kids: readonly number[] }>; finished: boolean } => {
  const found: Array<{ watched: Watched; kids: readonly number[] }> = [];
  let calls = 0;
  const canCall = (): boolean => calls < DISCOVERY_MAX_CALLS && budget.left > 0;
  const examine = (id: number): { watchable: boolean; old: boolean } => {
    calls += 1;
    const fetched = fetchItem(ctx, budget, id);
    if (fetched.gone) return { watchable: false, old: false };
    const { item } = fetched;
    const old = item.time !== null && item.time < watchStart;
    if (!old && isWatchable(item, owner) && item.time !== null) {
      found.push({ watched: { id, created: item.time, mark: 0, seen: 0 }, kids: item.kids });
      return { watchable: true, old };
    }
    return { watchable: false, old };
  };

  const newer = submitted.filter((id) => id > cursor.hi).sort(byIdAscending);
  let newerLeft = newer.length;
  for (const id of newer) {
    if (!canCall()) break;
    examine(id);
    cursor.hi = id;
    newerLeft -= 1;
  }

  if (!cursor.done) {
    const older = submitted.filter((id) => id < cursor.lo).sort(byIdDescending);
    let ended = false;
    for (const id of older) {
      if (cursor.items.length + found.length >= MAX_WATCHED_ITEMS) {
        ended = true;
        break;
      }
      if (!canCall()) break;
      const result = examine(id);
      cursor.lo = id;
      if (result.old) {
        ended = true;
        break;
      }
    }
    cursor.done = ended || older.every((id) => id >= cursor.lo);
  }
  return { found, finished: cursor.done && newerLeft === 0 };
};

/**
 * Handles the replies of one own item above its mark, oldest first, at most `REPLIES_PER_ITEM` requests, and stops at the call
 * budget or the message cap. Returns true when every reply above the mark was handled.
 */
const handleReplies = (
  ctx: ReadCtx, budget: Budget, watched: Watched, kids: readonly number[], messages: Message[], context: ReplyContext,
): boolean => {
  const pending = [...new Set(kids)].filter((kid) => kid > watched.mark).sort(byIdAscending);
  let requests = 0;
  for (const kid of pending) {
    if (messages.length >= context.cap || budget.left <= 0 || requests >= REPLIES_PER_ITEM) return false;
    requests += 1;
    const fetched = fetchItem(ctx, budget, kid);
    watched.mark = kid;
    if (fetched.gone) continue;
    const reply = toReply(fetched.item, watched.id, context.owner, context.now);
    if (reply === 'nameDropped') ctx.note(NOTE_NAME_DROPPED);
    else if (reply !== 'noise' && reply.createdUtc >= ctx.sinceUtc) messages.push(reply);
  }
  return true;
};

interface ReplyContext {
  readonly owner: string;
  readonly now: number;
  readonly cap: number;
}

export function check(ctx: CheckCtx): CheckResult | null {
  const name = (ctx.settings[SETTING_USER] ?? '').trim();
  if (!USER_NAME_PATTERN.test(name)) return null;
  const answer = ctx.call(ROUTE_USER, { path: { user: name } });
  if (answer.status === STATUS_OK && answer.json === null) return null;
  if (answer.status !== STATUS_OK) throw new Error(`user: unexpected status ${answer.status}`);
  const id = asText(asObject(answer.json)?.['id']);
  return id === name ? { userId: id, userName: id } : null;
}

export function read(ctx: ReadCtx): ReadResult {
  const owner = ownerOf(ctx);
  const now = toSeconds(ctx.nowUtc);
  const watchStart = now - WATCH_DAYS * SECONDS_PER_DAY;
  const budget: Budget = { left: CALL_BUDGET };
  const submitted = readSubmitted(ctx, budget, owner);
  let cursor = parseCursor(ctx.state);
  if (cursor === null) {
    if (ctx.state !== null) ctx.note(NOTE_STATE_RESET);
    const top = submitted.reduce((highest, id) => Math.max(highest, id), 0);
    cursor = { run: 0, hi: top, lo: top + 1, done: submitted.length === 0, items: [] };
  }
  cursor.run += 1;
  cursor.items = cursor.items.filter((item) => item.created >= watchStart);

  const messages: Message[] = [];
  const context: ReplyContext = { owner, now, cap: Math.min(ctx.maxMessages, MAX_NEW_MESSAGES) };
  const removed = new Set<number>();
  let incomplete = false;
  const handlePlan = (plan: ReadonlyArray<{ watched: Watched; kids: readonly number[] | null }>): void => {
    for (const entry of plan) {
      let kids = entry.kids;
      if (kids === null) {
        if (budget.left <= 0) {
          incomplete = true;
          break;
        }
        const fetched = fetchItem(ctx, budget, entry.watched.id);
        if (fetched.gone || fetched.item.deleted) {
          removed.add(entry.watched.id);
          continue;
        }
        kids = fetched.item.kids;
      }
      if (handleReplies(ctx, budget, entry.watched, kids, messages, context)) entry.watched.seen = cursor.run;
      else incomplete = true;
    }
  };
  const keep = (found: ReadonlyArray<{ watched: Watched; kids: readonly number[] }>): Array<{ watched: Watched; kids: readonly number[] }> => {
    cursor.items = [...cursor.items, ...found.map((entry) => entry.watched)].sort((left, right) => right.id - left.id).slice(0, MAX_WATCHED_ITEMS);
    return found.filter((entry) => cursor.items.includes(entry.watched));
  };

  const first = discover(ctx, budget, cursor, submitted, owner, watchStart);
  const kept = keep(first.found);
  const discovered = new Set(first.found.map((entry) => entry.watched.id));
  const stale = cursor.items
    .filter((item) => !discovered.has(item.id))
    .sort((left, right) => left.seen - right.seen || right.id - left.id)
    .slice(0, REFRESH_MAX_ITEMS);
  handlePlan([...kept.map((entry) => ({ watched: entry.watched, kids: entry.kids })), ...stale.map((watched) => ({ watched, kids: null }))]);

  let finished = first.finished;
  for (let round = 1; round < DISCOVERY_MAX_ROUNDS && !finished && budget.left >= DISCOVERY_MIN_CALLS_LEFT && messages.length < context.cap; round += 1) {
    const more = discover(ctx, budget, cursor, submitted, owner, watchStart);
    handlePlan(keep(more.found).map((entry) => ({ watched: entry.watched, kids: entry.kids })));
    finished = more.finished;
  }
  const complete = finished && !incomplete;
  cursor.items = cursor.items.filter((item) => !removed.has(item.id));

  messages.sort(byTimeThenId);
  return { messages, state: serializeCursor(cursor), complete };
}

export function readOne(ctx: ReadCtx, id: string, conversation: string | null): Message | null {
  if (!ITEM_ID_PATTERN.test(id) || (conversation !== null && !ITEM_ID_PATTERN.test(conversation))) throw new Error('malformed reference');
  const budget: Budget = { left: CALL_BUDGET };
  const owner = ownerOf(ctx);
  const reply = fetchItem(ctx, budget, Number(id));
  if (reply.gone || reply.item.parent === null) return null;
  const parentId = reply.item.parent;
  if (conversation !== null && Number(conversation) !== parentId) return null;
  if (conversation === null) {
    const parent = fetchItem(ctx, budget, parentId);
    if (parent.gone || !isWatchable(parent.item, owner)) return null;
  }
  const result = toReply(reply.item, parentId, owner, toSeconds(ctx.nowUtc));
  return typeof result === 'string' ? null : result;
}
