# Writing a channel plugin for Klacks.Distill

A channel plugin teaches Distill to read one more channel: a forum, a code host, a chat service. Distill is an inbox butler that
only reads. A plugin keeps it that way: it can ask for things, it can never write, send, vote or mark anything.

This guide is for people who write plugins. The design decisions behind it are in
`docs/superpowers/specs/2026-12-15-klacks-distill-channel-plugins-design.md`. The kit is in `Klacks.Distill.PluginKit/`,
two finished examples are in `Klacks.Distill.Plugins/` (`hacker-news`, `github`).

## 1. What a plugin can and cannot do

A plugin is a ZIP with a manifest and one JavaScript module. You write it in TypeScript; the kit checks the types and bundles it.
Distill runs the module in a sandbox inside the server process.

**A plugin can**

- poll a channel with a pasted credential or with none (a token, a user name, a server address),
- call the routes it declared in its manifest, one request after the other,
- turn the answers into messages that are addressed to the owner (a mention, a reply, a direct message),
- keep a small state (at most 2,000 characters) between two runs,
- show a web link for each message.

**A plugin cannot**

- open a network connection, read a file, read the clock, start a timer, or call anything that is not a declared route,
- see a secret. The host adds the credential to the request itself. The script never receives it and cannot send it anywhere,
- write: only `GET`, and `POST` with a JSON body of declared keys (a POST route must say why it only reads),
- run an OAuth flow, keep a login session (a service where you log in with a name and a password and get a session, such as Bluesky),
  stream, read end-to-end encrypted messages or talk to a server in the local network. These are out of scope in version 1,
- use `eval`, the `Function` constructor, imports or any host object. Each run starts a fresh engine.

**The honest limit.** A plugin can pass on what it reads to the hosts it declares, inside a path, a query or a body value.
The host cannot tell this from a normal request. Distill says so in the install preview and on the download page, and shows the
fixed hosts that are not the channel's own server first. **Declare as few hosts as you can**, and never declare a host you do not need.

## 2. Your first plugin in ten minutes

You need Node.js 22.22 or newer (or 24.14 or newer). Nothing else is installed globally.

1. Create the project:

   ```
   distill-plugin new my-channel
   cd my-channel
   npm ci
   ```

   This copies the template. Without the command, copy `Klacks.Distill.PluginKit/template/` by hand.
2. Edit `manifest.json`: set `id` (`my-channel`), `name`, `description`, `author`, the `fields` the owner fills in and the `routes` you need.
3. Edit `src/plugin.ts`: write `check`, `read` and `readOne` (section 5).
4. Write a recording of one run (section 8): the settings, the answers of the channel, the messages you expect.
5. Build and play it:

   ```
   npm run build
   distill-plugin validate .
   distill-plugin run . --replay recordings/first-run.json
   ```

6. Try it against the real channel, with your own credential in an environment variable (never on the command line):

   ```
   distill-plugin run . --live
   ```

7. Pack it (section 9) and install it in Distill: Settings, Plugins, choose the ZIP, read the preview, confirm.

The folder after `npm run build` holds `dist/` with exactly what goes into the package: `plugin.js`, `plugin.ts` (the readable
source), `manifest.json`, `i18n/`, `README.md` and `LICENSE`.

## 3. The package

A ZIP of at most 512 KiB, at most 20 entries, at most 1 MiB unpacked. No folders except `i18n/`, no duplicate names, no path
tricks. Allowed entries and nothing else:

| Entry | Meaning |
|---|---|
| `manifest.json` | required |
| `plugin.js` | required, UTF-8, at most 256 KiB, one ES2022 module |
| `plugin.ts` | optional readable source, at most 256 KiB. Distill never runs or compiles it |
| `i18n/de.json`, `en.json`, `fr.json`, `it.json` | optional translations |
| `README.md`, `LICENSE` | optional, shown to the owner |
| `signature.sig` | optional publisher signature |

Package `type` is `channel`. The value `language` is reserved for later and is refused with its own error today.

## 4. The manifest

```json
{
  "format": 1,
  "type": "channel",
  "id": "my-channel",
  "version": "1.0.0",
  "name": "My Channel",
  "description": "Replies to your posts",
  "author": "Your name",
  "homepage": "https://example.org",
  "licence": "AGPL-3.0-only",
  "minDistillApi": 1,
  "fields": [
    { "key": "server", "type": "host", "label": "Server", "required": true },
    { "key": "user", "type": "text", "label": "User name", "required": true, "maxLength": 100 },
    { "key": "token", "type": "secret", "label": "Access token", "help": "Where to get it", "required": true }
  ],
  "routes": [
    { "name": "item", "method": "GET", "host": "hacker-news.firebaseio.com", "path": "/v0/item/{id}.json", "query": [], "auth": "none" },
    { "name": "list", "method": "POST", "host": "{server}", "path": "/api/list", "body": ["limit"], "auth": "token", "reason": "The API reads by POST" }
  ],
  "auth": { "token": { "type": "bearer", "secret": "token" } },
  "openLink": "https://news.ycombinator.com/item?id={id}"
}
```

`Klacks.Distill.PluginKit/manifest.schema.json` is a JSON Schema (draft-07) for this file. Point your editor at it. Rules that
need two parts of the manifest at once (unique keys, at most one host field, secrets that exist) are checked by `distill-plugin validate`.

| Key | Rule |
|---|---|
| `format` | `1` |
| `type` | `channel` |
| `id` | `[a-z][a-z0-9-]{2,39}`. It is the identity of the plugin and cannot change |
| `version` | `X.Y.Z`, each part a number of at most six digits without leading zeros |
| `name` (required), `description`, `author` | plain text: no `<`, no `>`, no control characters, no leading or trailing space. Name at most 60 characters, description 300, author 80. Give an author anyway: the install preview shows it |
| `homepage` | optional, `https` only, no user name in the address, at most 300 characters |
| `licence` | optional, a short licence name, at most 60 characters |
| `minDistillApi` | the script API the plugin needs. Only `1` exists; a higher number is refused (`apiTooNew`) |
| `openLink` | optional. `https` only. The host part is a fixed host name or exactly `{key}` of your host field (in the example `{server}`, because the field is called `server`). The rest may only use the placeholders `{id}` and `{conversation}`, which the host replaces and percent-encodes. At most 300 characters |

### Fields

At most 8. A field has `key`, `type`, `label`, optional `help`, `required` and `maxLength`.

| `type` | Meaning |
|---|---|
| `host` | The address of a server the owner runs. At most one. Checked as a public host name: lower case after normalising, at least two labels, a top level of letters only (or `xn--`), no IP address, no port, and no name ending in `.local`, `.localhost`, `.internal`, `.lan`, `.home.arpa`, `.test` or `.invalid` |
| `text` | A value stored in the clear. It reaches the script in `ctx.settings` |
| `secret` | Stored encrypted. **It never reaches the script.** It is only used for the credential of a route |

Label at most 80 characters, help at most 400. `maxLength` (1 to 2,000) is not allowed on a `host` field. Keys are a lower-case letter followed by letters, digits and underscores, at most 32 characters; keys are unique.

### Routes

At most 20. A route is the only way the script reaches the world.

| Key | Rule |
|---|---|
| `name` | what the script passes to `ctx.call`: a lower-case letter, then letters, digits, `_` and `-`, at most 40 characters; unique |
| `method` | `GET`, or `POST` with a JSON body. No other method |
| `host` | a fixed public host name, or exactly the `{key}` of the host field. Always HTTPS on port 443 |
| `path` | starts with `/`, at most 200 characters and 16 segments, no empty segment, no `.` or `..`. A literal segment uses `[A-Za-z0-9._~:@!$+=-]`. A placeholder `{x}` is one whole segment, optionally followed by literal characters (`{id}.json`). The value you pass must match `[A-Za-z0-9._~:@!$+=-]{1,200}` and may not be `.` or `..`. A placeholder name is used once per path |
| `query` | the allowed query keys (GET only; at most 16, each 1 to 40 of `A-Za-z0-9._~[]-`) |
| `body` | the allowed keys of the JSON body (POST only, optional, at most 16, each a letter or `_` followed by letters, digits and `_`) |
| `auth` | `none` or the name of an entry of `auth` |
| `reason` | POST only, required: why this POST only reads. The install preview lists every POST route as "Distill cannot prove that this only reads" |

### Credentials (`auth`)

| `type` | Fields | What the host does |
|---|---|---|
| `bearer` | `secret` | sends `Authorization: Bearer <secret>` |
| `header` | `header`, `prefix`, `secret` | sends `<header>: <prefix><secret>`. The header name is 1 to 64 letters, digits and dashes and may not be Host, Cookie, Cookie2, Set-Cookie, Transfer-Encoding, Connection, Keep-Alive, Upgrade, TE, Trailer, Expect, Via, Forwarded, User-Agent, Accept, Range, Origin, Referer, Date, Max-Forwards, Pragma, Cache-Control, or start with Content-, Proxy-, Sec-, X-Forwarded-, Accept- or If-. The prefix is at most 40 printable ASCII characters |
| `basic` | `user` (a text field), `secret` | sends HTTP basic authentication |
| `body` | `key`, `secret` | puts the secret into this key of the JSON body of a POST route |

A credential never goes into the query or the path. The script cannot set the credential's key or header itself.

### Translations

`i18n/<language>.json` for `de`, `en`, `fr`, `it`:

```json
{
  "name": "My Channel",
  "description": "Replies to your posts",
  "fields": { "user": { "label": "User name", "help": "As written on the site" } }
}
```

The text in `manifest.json` is the fallback.

## 5. The script

The script is one module with three exported functions. The types are in `distill-plugin.d.ts`; the template has a copy in `types/`.

```ts
import type { CheckCtx, CheckResult, Message, ReadCtx, ReadResult } from '../types/distill-plugin';

export function check(ctx: CheckCtx): CheckResult | null { /* ... */ }
export function read(ctx: ReadCtx): ReadResult { /* ... */ }
export function readOne(ctx: ReadCtx, id: string, conversation: string | null): Message | null { /* ... */ }
```

Calls are synchronous. Do not use `async`, `await` or promises. There is no `fetch`, `console`, `setTimeout`, `URL`, `process` or
`require`; the template's `tsconfig.json` has no DOM and no Node types, so using them does not compile. The one global object is
`distill`.

### `ctx`

| Member | Meaning |
|---|---|
| `settings` | the `text` and `host` fields of the account, by key. Never a secret |
| `account` | `{ userId, userName }` as `check` returned them; `null` in `check` |
| `state` | the string your last `read` returned; `null` before the first run and in `check` |
| `sinceUtc` | the earliest time that matters. The host drops older messages, so do not fetch them |
| `nowUtc` | the time of the run. **Use it instead of the clock.** Clamp message times to it |
| `maxMessages` | the most messages the host takes from one run (at most 100) |
| `call(route, { path, query, body })` | calls a declared route, returns `{ status, json }` |
| `note(code)` | writes a short code to the log of the dev runner; does nothing in the server. Never put content in it |

All of `ctx` is frozen. Timestamps are strings like `2026-12-02T12:00:00Z` (UTC, seconds, trailing `Z`).

### `ctx.call`

```ts
const answer = ctx.call('item', { path: { id: 8863 } });
const list = ctx.call('notifications', { query: { since: ctx.sinceUtc, page: 1 } });
```

- `path` has one value for every `{placeholder}` of the route's path, no more and no fewer.
- `query` may only use keys listed in the route. Numbers and booleans are sent as text.
- `body` is only for POST routes and may only use keys listed in the route.
- The result is `{ status, json }`. `json` is the parsed body, or `null` when the body is empty, not JSON or the JSON value `null`.
- At most 20 calls per run and 1 MiB per answer. Anything that breaks a rule ends the run with `pluginFailed`.

The host ends the run itself, and the script cannot catch it, when the status is:

| Status | The run ends as |
|---|---|
| 401 | sign-in required |
| 429 | rate limited |
| 5xx, a redirect or a transport error | unavailable |

Every other status (2xx, 403, 404, ...) reaches the script. Decide yourself what a 403 or a 404 means for your channel.

### `check(ctx)`

Called when the owner connects an account. Use one or a few calls to find out who the credential belongs to.

- Return `{ userId, userName }` when the account is accepted. `userId` is the stable id at the channel; Distill stores a keyed hash of it.
- Return `null` when the channel does not accept the account: an unknown user, a refused token, a name that is invalid.
- Throw an error when your plugin cannot decide (an unexpected status). The run ends with `pluginFailed`.

### `read(ctx)`

Called on every poll. Return the new messages and the new state:

```ts
return { messages, state, complete };
```

| Field | Meaning |
|---|---|
| `messages` | the new messages for the owner, oldest first, at most `ctx.maxMessages` |
| `state` | a string of at most 2,000 characters that your next run receives as `ctx.state`; `null` keeps the stored one. The host stores it only after it stored the messages |
| `complete` | `true` when the run reached the end of what was available and the next run only looks for newer things; `false` when a limit cut work the run knew about or had begun, so Distill should read again soon |

Keep the state small and plan it. With 20 calls a run you often cannot read everything at once. Store what lets the next run continue
without reading the same thing again, and make sure no item is skipped when a run stops early. The Hacker News plugin shows a state
with one mark per watched item and a rotation.

### `readOne(ctx, id, conversation)`

Called to read one stored message again. `id` and `conversation` are exactly the values of the `Message` your script returned before;
`conversation` is `null` when the message had none. Nothing has to be split or parsed. Return the message, or `null` when it is gone or
no longer addressed to the owner.

### A message

| Field | Meaning |
|---|---|
| `id`, `conversation?` | characters `A-Z a-z 0-9 . _ ~ : @ ! $ + = -`, at most 98 characters together. Stored as `id` or `conversation|id` |
| `kind` | `mention`, `reply` or `direct` |
| `senderName`, `senderAddress` | who wrote it (not empty) |
| `text` | plain text. HTML is your job, see below |
| `createdUtc` | when it was created, not later than `ctx.nowUtc` |
| `isBot` | true when you know the sender is a bot |

Only what is addressed to the owner is a message. Everything else is noise: leave it out. The host cleans and cuts every text with
its own rules, and drops malformed, future and too old messages. Mode (notify only or distill), preview, bot switch, backlog and
retention are applied by Distill as for every chat source. A new plugin account starts in "notify only".

The `id` must be stable and unique. If one thing at the channel can change and should be reported again (a thread that gets a new
comment), put the change into the id, as the GitHub plugin does with the update time.

### `distill.htmlToText(html)`

Turns HTML into plain text: tags are dropped and their text kept, a `p` after some text starts a paragraph, `br` starts a line,
`script` and `style` are skipped, character references are decoded. It never renders anything. Cut very long HTML before you pass it in.

## 6. Limits per run

| Limit | Value |
|---|---|
| route calls | 20 |
| size of one answer | 1 MiB |
| script time (not counting the wait for the network) | 5 s |
| script memory | 64 MiB |
| recursion depth | 100 |
| regular expression time | 1 s |
| messages | 100 (and `ctx.maxMessages`) |
| state | 2,000 characters |

## 7. Errors

An account shows one fixed code, never a text of the plugin:

| Code | Cause |
|---|---|
| `PluginMissing` | the plugin was removed or disabled |
| `PluginFailed` | the script threw, returned something malformed, called an undeclared route, broke a limit or made the 21st call |
| `PluginUnavailable` | the host got a transport error, a 5xx or a redirect |
| `PluginRateLimited` | the host got a 429 |
| `PluginTimeLimit` | the script used more than 5 s |

The account shows the code in PascalCase (`PluginFailed`); recordings and the replay use the same code in camelCase (`pluginFailed`). A 401 asks the owner to sign in again. When a run ends in any of these ways, the messages it found are lost and the state stays as it
was, so the next run repeats the work. Design for that: do not rely on a half-finished run.

Distill never shows the text of a thrown error to the owner. In the dev runner you see it.

## 8. Recordings (replay tests)

A recording is a JSON file that plays one run without a network, an account or a secret. Put recordings in `recordings/`.
`Klacks.Distill.PluginKit/recording.schema.json` describes the format.

```json
{
  "format": 1,
  "description": "First run: two messages arrive",
  "entry": "read",
  "settings": { "server": "inbox.example.org" },
  "account": { "userId": "u-17", "userName": "Anna Example" },
  "state": null,
  "nowUtc": "2026-12-15T10:00:00Z",
  "sinceUtc": "2026-12-08T10:00:00Z",
  "callOrder": "ordered",
  "calls": [
    { "route": "messages", "query": { "since": "2026-12-08T10:00:00Z", "limit": 50 },
      "answer": { "status": 200, "json": { "items": [] } } }
  ],
  "expect": { "result": { "messages": [], "state": null, "complete": true } }
}
```

| Key | Meaning |
|---|---|
| `entry` | `check`, `read` or `readOne` |
| `id`, `conversation` | `readOne` only: the second and third argument (`conversation` is `null` or left out when the message has none) |
| `settings` | values of the non-secret fields. **A recording never holds a secret**; a secret field here fails the test |
| `account` | `{ userId, userName }`; `null` for `check` |
| `state` or `stateJson` | the state the run starts with; `stateJson` is a JSON value that the runner turns into the state string |
| `nowUtc`, `sinceUtc`, `maxMessages` | the corresponding `ctx` values (`maxMessages` defaults to 100) |
| `callOrder` | `ordered` (default): the script must make exactly these calls in this order. `keyed`: any order, each call matched by route, path, query and body, each used once |
| `calls` | the expected route calls (`route`, `path`, `query`, `body` without any secret) and the `answer` (`status`, `json`) to give |
| `expect.result` | what the entry point returns. For `read`, use `state` (the exact string) or `stateJson` (compared as JSON) |
| `expect.error` | instead of a result: `signInRequired`, `pluginRateLimited`, `pluginUnavailable`, `pluginFailed` or `pluginTimeLimit` |
| `expect.notes` | optional: the codes passed to `ctx.note`, in order |

The test fails when the script makes a call that is not in the recording, when a listed call is never made, when the call is not
declared in the manifest, when the result differs, or when a message is malformed. A status of 401, 429 or 5xx in an answer ends the
run in the host exactly as it does for real; write the code you expect in `expect.error`.

Write at least these recordings: a first run, a follow-up run that starts from the state of the first, an empty result, malformed or
foreign items in the answer, a 404, and one for every host-ended status. Recorded answers must come from the real channel's
documentation or from a real answer with the private parts removed.

`distill-plugin run . --replay <file>` plays one recording. `distill-plugin run . --live` runs the real script against the real
channel with the credential from the environment variable `DISTILL_PLUGIN_SECRET_<FIELD KEY IN CAPITALS>` (or a prompt when it is not
set), never from an argument, and prints the messages without storing anything.

## 9. Packing and signing

```
distill-plugin pack .
distill-plugin sign my-channel-1.0.0.zip --key signing-key.pem
```

`pack` runs the template's `npm run build` (type check and bundle), checks the result like `validate`, and writes the ZIP.
`sign` adds `signature.sig`. The signature (ECDSA P-256, SHA-256, DER encoded as in RFC 3279) covers the list of `name + "\n" + sha256 hex (lower case) + "\n"`, sorted by name (ordinal),
of every entry except `signature.sig`, so changing any file breaks it. An unsigned plugin installs too, with a clear warning; a
signature only says who published the package.

Installing, updating, enabling and removing a plugin need an unrestricted session and write a security alert, because foreign code
reads messages. A plugin that still has accounts cannot be removed. An update is refused when it drops or retypes a field an account
uses; when it adds a host, a POST route or a new use of a secret, the install preview says so.

## 10. Checklist before you publish

- [ ] `id` is final and unique; `version` is higher than the last one; `licence` and `LICENSE` match.
- [ ] Every host in `routes` is needed. Hosts other than the channel's own server are explained in the README.
- [ ] Every POST route has a `reason` that is true.
- [ ] No secret is in the script, the manifest, a recording, the README or the history of your repository.
- [ ] `check` returns `null` for a refused account and throws only for the unexpected.
- [ ] `read` only returns what is addressed to the owner, oldest first, never later than `ctx.nowUtc`, never more than `ctx.maxMessages`.
- [ ] The state is under 2,000 characters in the worst case and a run that stops early skips nothing.
- [ ] No more than 20 calls in the worst case, and a plan for what happens when the limit stops a run.
- [ ] Message ids are stable, characters are valid, `conversation` and `id` together are at most 98 characters.
- [ ] `distill-plugin validate .` is clean and every recording passes.
- [ ] The README says what the plugin reads, which hosts it reaches, which credential it needs, what it cannot do, and, if you did not run it against the real service, says so.
- [ ] Translations exist for `de`, `en`, `fr`, `it` (or you accept the English fallback).
- [ ] You ran it against the real channel (`--live`) at least once with your own account.
