// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Types of the script contract (API 1) of a CogiArt.Auditus channel plugin: what the host hands to the three entry points
 * `check`, `read` and `readOne`, what they must return, and the one global object `auditus`.
 *
 * A plugin script performs no I/O of its own. It reads the world only through `ctx.call`, which names a route declared in
 * `manifest.json`. The host builds the address, checks it, adds the credential and sends the request, so the script never sees
 * a secret. Calls are synchronous: do not use `async`, `await` or promises. There is no `fetch`, no timers, no `console`, no
 * `eval`, no imports and no access to the host; the tsconfig of the template contains no DOM and no Node types on purpose.
 *
 * Every timestamp is a string in the form `2026-12-02T12:00:00Z` (UTC, seconds, trailing `Z`). The host passes it in that form
 * and expects it back in that form; never read the clock, use `ctx.nowUtc`.
 *
 * Where the written design leaves a detail open, the comment says "Kit rule"; the .NET runner implements the same rule.
 */

/** A UTC timestamp, `YYYY-MM-DDTHH:MM:SSZ`. */
export type UtcTimestamp = string;

/** Any JSON value. */
export type JsonValue = null | boolean | number | string | JsonValue[] | { [key: string]: JsonValue };

/** The kind of a message: someone named the owner, someone answered the owner, or something was sent to the owner directly. */
export type MessageKind = 'mention' | 'reply' | 'direct';

/**
 * The account a run belongs to, as `check` answered it when the account was created.
 * @param userId - Stable id of the owner at the channel; the key for "is this addressed to me"
 * @param userName - Human-readable name of the owner at the channel
 */
export interface Account {
  readonly userId: string;
  readonly userName: string;
}

/**
 * The arguments of one route call. Only what the route declares is allowed; anything else ends the run with `pluginFailed`.
 * @param path - One value per `{placeholder}` of the route path; each value must match `[A-Za-z0-9._~:@!$+=-]{1,200}`
 * @param query - Values for the query keys listed in the route; numbers and booleans are written as text
 * @param body - A JSON object whose keys are listed in the `body` of a POST route; never put a secret here
 */
export interface CallArguments {
  readonly path?: Readonly<Record<string, string | number>>;
  readonly query?: Readonly<Record<string, string | number | boolean>>;
  readonly body?: Readonly<Record<string, JsonValue>>;
}

/**
 * The answer to a route call. The host ends the run itself, uncatchable by the script, on 401 (sign-in required), 429 (rate
 * limited), a transport error, 5xx or a redirect (unavailable). Every other status (2xx, 3xx without redirect, 403, 404, ...)
 * reaches the script.
 * @param status - The HTTP status code
 * @param json - The parsed body; `null` when the body is empty, is not JSON or is the JSON value `null`
 */
export interface CallResult {
  readonly status: number;
  readonly json: JsonValue;
}

/**
 * What the host hands to every entry point. The object and everything in it is frozen.
 * @param settings - The non-secret fields of the account, by field key; a missing optional field is absent
 * @param account - The account of the run; `null` in `check`
 * @param state - The string the last `read` returned as `state`; `null` before the first run and in `check`
 * @param sinceUtc - Earliest time that matters; the host drops older messages, so the script need not fetch them
 * @param nowUtc - The time of the run; messages dated later are clamped to it by the host, clamp them yourself too
 * @param maxMessages - Most messages the host takes from one run (at most 100)
 * @param call - Calls a declared route and returns the answer; at most 20 calls per run, the 21st ends the run with `pluginFailed`
 * @param note - Records a short code in the log of the dev runner; does nothing in the server, never put content in it
 */
export interface Ctx {
  readonly settings: Readonly<Record<string, string>>;
  readonly account: Account | null;
  readonly state: string | null;
  readonly sinceUtc: UtcTimestamp;
  readonly nowUtc: UtcTimestamp;
  readonly maxMessages: number;
  call(route: string, args?: CallArguments): CallResult;
  note(code: string): void;
}

/** The context of `check`: there is no account yet. */
export interface CheckCtx extends Ctx {
  readonly account: null;
  readonly state: null;
}

/** The context of `read` and `readOne`: the account exists. */
export interface ReadCtx extends Ctx {
  readonly account: Account;
}

/**
 * One message addressed to the owner. Only what is addressed to the owner is a message; everything else is noise.
 * The host cleans and cuts every text with its own rules and drops malformed, future and too old messages.
 * @param id - Id of the message at the channel; `[A-Za-z0-9._~:@!$+=-]`; with `conversation` at most 98 characters together
 * @param conversation - Optional id of the thread the message belongs to; same characters; stored as `conversation|id`
 * @param kind - `mention`, `reply` or `direct`
 * @param senderName - Display name of the sender
 * @param senderAddress - Address or handle of the sender
 * @param text - Plain text; HTML is the script's job, see `auditus.htmlToText`
 * @param createdUtc - When the message was created
 * @param isBot - True when the sender is known to be a bot
 */
export interface Message {
  readonly id: string;
  readonly conversation?: string;
  readonly kind: MessageKind;
  readonly senderName: string;
  readonly senderAddress: string;
  readonly text: string;
  readonly createdUtc: UtcTimestamp;
  readonly isBot: boolean;
}

/**
 * The answer of `check`, returned when the account is accepted.
 * @param userId - Stable id of the owner at the channel (stored hashed, never shown)
 * @param userName - Human-readable name of the owner
 */
export interface CheckResult {
  readonly userId: string;
  readonly userName: string;
}

/**
 * The answer of `read`.
 * @param messages - New messages for the owner, oldest first; at most `ctx.maxMessages`
 * @param state - What the next run receives as `ctx.state` (at most 2,000 characters); `null` keeps the stored state. The host stores it only after it stored the messages
 * @param complete - Kit rule: true when the run reached the end of what was available (the next run only looks for newer things); false when a limit cut work that the run knew about or had begun, so the host should read again soon (not looking at everything on purpose, as a rotation does, is not a cut)
 */
export interface ReadResult {
  readonly messages: readonly Message[];
  readonly state: string | null;
  readonly complete: boolean;
}

/**
 * Checks the settings and the credential of a new account with one or a few route calls.
 * Return the owner, or `null` when the channel does not accept the account (unknown user, refused token). Throwing ends the run
 * with `pluginFailed`. Kit rule: `null` is the "credential refused" answer, a thrown error is "the plugin broke".
 */
export type CheckFunction = (ctx: CheckCtx) => CheckResult | null;

/** Reads what is new since `ctx.state` and returns it. A thrown error ends the run with `pluginFailed` and keeps the old state. */
export type ReadFunction = (ctx: ReadCtx) => ReadResult;

/**
 * Reads one stored message again, for example to show it in full. The host passes the message as it stored it: the `id` and the
 * `conversation` of the `Message` the script once returned (`null` when it had none). Return the message, or `null` when it is
 * gone or no longer addressed to the owner.
 */
export type ReadOneFunction = (ctx: ReadCtx, id: string, conversation: string | null) => Message | null;

/**
 * The one global object of the sandbox.
 * @param htmlToText - Turns HTML into plain text: tags are dropped and their text kept, a `p` after some text starts a paragraph, `br` a line, script and style are skipped, character references are decoded; never renders anything
 */
export interface Auditus {
  htmlToText(html: string): string;
}

declare global {
  const auditus: Auditus;
}
