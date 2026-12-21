# Writing a channel plugin for CogiArt.Auditus

A channel plugin teaches Auditus to read one more channel: a forum, a code host, a chat service. Auditus is an inbox butler that
only reads. A plugin keeps it that way: it can ask for things, it can never write, send, vote or mark anything.

This guide is for people who write plugins. The design decisions behind it are in
`docs/superpowers/specs/2026-12-15-cogiart-auditus-channel-plugins-design.md`. The kit is in `CogiArt.Auditus.PluginKit/`,
two finished examples are in `CogiArt.Auditus.Plugins/` (`hacker-news`, `github`). The `hacker-news` plugin is called "Hacker News (example)":
Auditus has a built-in Hacker News channel and refuses a plugin that takes the name of a built-in channel, so this one only serves as a
runnable example that needs no account, no key and no sign-in. `packages/index.json` marks it with `"example": true`, so that a download
page can leave it out or label it. Use the built-in channel for real use.

## 1. What a plugin can and cannot do

A plugin is a ZIP with a manifest and one JavaScript module. You write it in TypeScript; the kit checks the types and bundles it.
Auditus runs the module in a sandbox inside the server process.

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
The host cannot tell this from a normal request. Auditus says so in the install preview and on the download page, and shows the
fixed hosts that are not the channel's own server first. **Declare as few hosts as you can**, and never declare a host you do not need.

## 2. Your first plugin in ten minutes

You need Node.js 22.22 or newer (or 24.14 or newer) and the .NET 10 SDK. Nothing else is installed globally. The tool is built once
from the Auditus repository:

```
dotnet build CogiArt.Auditus.PluginKit/cli -c Release
```

The program is `auditus-plugin` (`auditus-plugin.exe` on Windows) in `CogiArt.Auditus.PluginKit/cli/bin/Release/net10.0/`; `dotnet
auditus-plugin.dll` works on every system. Put the folder on your `PATH` or call the program by its path. Section 11 lists every command, option and exit code.

1. Create the project:

   ```
   auditus-plugin new my-channel
   cd my-channel
   npm ci
   ```

   This copies the template. Without the tool, copy `CogiArt.Auditus.PluginKit/template/` by hand.
2. Edit `manifest.json`: set `id` (`my-channel`), `name`, `description`, `author`, the `fields` the owner fills in and the `routes` you need.
3. Edit `src/plugin.ts`: write `check`, `read` and `readOne` (section 5).
4. Write a recording of one run (section 8): the settings, the answers of the channel, the messages you expect.
5. Build and play it:

   ```
   npm run build
   auditus-plugin validate .
   auditus-plugin run . --replay recordings
   ```

6. Try it against the real channel. Settings are `--set key=value`; a secret goes into an environment variable, never onto the
   command line:

   ```
   AUDITUS_PLUGIN_SECRET_TOKEN=... auditus-plugin run . --live read --set user=anna
   ```

7. Pack it (section 9) and install it in Auditus: Settings, Plugins, choose the ZIP, read the preview, confirm.

The folder after `npm run build` holds `dist/` with exactly what goes into the package: `plugin.js`, `plugin.ts` (the readable
source), `manifest.json`, `i18n/`, `README.md` and `LICENSE`.

## 3. The package

A ZIP of at most 512 KiB, at most 20 entries, at most 1 MiB unpacked. No folders except `i18n/`, no duplicate names, no path
tricks. Allowed entries and nothing else:

| Entry | Meaning |
|---|---|
| `manifest.json` | required, at most 64 KiB |
| `plugin.js` | required, UTF-8, at most 256 KiB, one ES2022 module |
| `plugin.ts` | optional readable source, at most 256 KiB. Auditus never runs or compiles it |
| `i18n/de.json`, `en.json`, `fr.json`, `it.json` | optional translations, at most 64 KiB each |
| `README.md`, `LICENSE` | optional, shown to the owner |
| `signature.sig` | optional publisher signature, at most 1 KiB |

Package `type` is `channel`. The value `language` is reserved for later and is refused with its own error today.

Text files must be strict UTF-8. The ZIP the kit writes uses LF line ends, sorted names, no compression and a fixed time stamp, so the same
sources give the same bytes and the same SHA-256 on every machine (section 9).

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
  "minAuditusApi": 1,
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

`CogiArt.Auditus.PluginKit/manifest.schema.json` is a JSON Schema (draft-07) for this file. Point your editor at it. Rules that
need two parts of the manifest at once (unique keys, at most one host field, secrets that exist) are checked by `auditus-plugin validate`.

| Key | Rule |
|---|---|
| `format` | `1` |
| `type` | `channel` |
| `id` | `[a-z][a-z0-9-]{2,39}`. It is the identity of the plugin and cannot change |
| `version` | `X.Y.Z`, each part a number of at most six digits without leading zeros |
| `name` (required), `description`, `author` | plain text: no `<`, no `>`, no control characters, no direction or invisible format characters (the host removes them from every other text, so a manifest that holds one is refused; only the zero-width joiner and non-joiner are allowed), no leading or trailing space. Name at most 60 characters, description 300, author 80. The name may not be the name of a built-in channel (Slack, Telegram, Hacker News, Mail, Signal ...): it is compared by letters and digits only and without regard to case, so "Hacker-News" and "hacker news" are refused too; "Hacker News (example)" is not. The same holds for the name in every `i18n/*.json`. Give an author anyway: the install preview shows it. The same rule holds for every field label (80), field help (400), POST `reason` (300) and every text in `i18n/*.json` |
| `homepage` | optional, `https` only, no user name in the address, at most 300 characters |
| `licence` | optional, a short licence name, at most 60 characters |
| `minAuditusApi` | the script API the plugin needs. Only `1` exists; a higher number is refused (`apiTooNew`) |
| `openLink` | optional. `https` only. The host part is a fixed host name or exactly `{key}` of your host field (in the example `{server}`, because the field is called `server`). The rest may only use the placeholders `{id}` and `{conversation}`, which the host replaces and percent-encodes. At most 300 characters |

### Fields

At most 8. A field has `key`, `type`, `label`, optional `help`, `required` and `maxLength`.

| `type` | Meaning |
|---|---|
| `host` | The address of a server the owner runs. At most one. Checked as a public host name: lower case after normalising, at least two labels, a top level of letters only (or `xn--`), no IP address, no port, and no name ending in `.local`, `.localhost`, `.internal`, `.lan`, `.home.arpa`, `.test` or `.invalid` |
| `text` | A value stored in the clear. It reaches the script in `ctx.settings`, so the plugin can see it, and Auditus tells the owner so when the account is set up. **Never ask for a key, token or password in a text field; use `secret`** |
| `secret` | Stored encrypted. **It never reaches the script.** It is only used for the credential of a route. Auditus refuses a value shorter than 8 characters (the host could not recognise it when an answer repeats it) |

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
| `reason` | POST only, required: why this POST only reads. The install preview lists every POST route as "Auditus cannot prove that this only reads" |

### Credentials (`auth`)

| `type` | Fields | What the host does |
|---|---|---|
| `bearer` | `secret` | sends `Authorization: Bearer <secret>` |
| `header` | `header`, `prefix`, `secret` | sends `<header>: <prefix><secret>`. The header name is 1 to 64 letters, digits and dashes and may not be Host, Cookie, Cookie2, Set-Cookie, Transfer-Encoding, Connection, Keep-Alive, Upgrade, TE, Trailer, Expect, Via, Forwarded, User-Agent, Accept, Range, Origin, Referer, Date, Max-Forwards, Pragma, Cache-Control, X-HTTP-Method-Override, X-Method-Override, X-HTTP-Method, X-Original-URL, X-Rewrite-URL (headers that change the method or the address on the way), or start with Content-, Proxy-, Sec-, X-Forwarded-, Accept- or If-. The prefix is at most 40 printable ASCII characters |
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

The text in `manifest.json` is the fallback. A translation may only name fields that exist and follows the plain-text rule above.

## 5. The script

The script is one module with three exported functions. The types are in `auditus-plugin.d.ts`; the template has a copy in `types/`.

```ts
import type { CheckCtx, CheckResult, Message, ReadCtx, ReadResult } from '../types/auditus-plugin';

export function check(ctx: CheckCtx): CheckResult | null { /* ... */ }
export function read(ctx: ReadCtx): ReadResult { /* ... */ }
export function readOne(ctx: ReadCtx, id: string, conversation: string | null): Message | null { /* ... */ }
```

Calls are synchronous. Do not use `async`, `await` or promises.

**The compiled `plugin.js` must not hold a template literal with an expression** (`` `a ${b}` ``, also a tagged one): the sandbox cannot count the memory
of a template, so the host refuses the package as `scriptInvalid`. You still write template literals in `plugin.ts`: the kit's build
(`scripts/build.mjs`, `npm run build`) lowers them to string concatenation with esbuild (`supported: { 'template-literal': false }`), and the
bundles of the template and both reference plugins contain none. Keep that option if you change the build, and never ship a `plugin.js`
from another tool. `scriptInvalid` also means that `plugin.js` does not parse as an ES module or is nested too deeply to be read.
`auditus-plugin validate` names the line of the first offending template and says that the kit's build solves it; the kit's tests do
the same for the bundles of the projects. There is no `fetch`, `console`, `setTimeout`, `URL`, `process` or
`require`; the template's `tsconfig.json` has no DOM and no Node types, so using them does not compile. The one global object is
`auditus`.

### `ctx`

| Member | Meaning |
|---|---|
| `settings` | the `text` and `host` fields of the account, by key. Never a secret |
| `account` | `{ userId, userName }` as `check` returned them; `null` in `check` |
| `state` | the string your last `read` returned; `null` before the first run and in `check` and `readOne` |
| `sinceUtc` | the earliest time that matters. The host drops older messages, so do not fetch them. In `check` it is `nowUtc`, in `readOne` it is `0001-01-01T00:00:00Z` |
| `nowUtc` | the time of the run. **Use it instead of the clock.** Clamp message times to it |
| `maxMessages` | the most messages the host takes from one run (at most 100; 100 in `check`, 1 in `readOne`) |
| `call(route, { path, query, body })` | calls a declared route, returns `{ status, json }` |
| `note(code)` | writes a short code (1 to 40 of `A-Za-z0-9._-`, at most 100 per run) to the output of the dev tool; does nothing in the server. Never put content in it |

All of `ctx` is frozen. Timestamps are strings like `2026-12-02T12:00:00Z` (UTC, seconds, trailing `Z`).

### `ctx.call`

```ts
const answer = ctx.call('item', { path: { id: 8863 } });
const list = ctx.call('notifications', { query: { since: ctx.sinceUtc, page: 1 } });
```

- The second argument may only have the keys `path`, `query` and `body`. Their values in `path` and `query` are strings, numbers or booleans.
- `path` has one value for every `{placeholder}` of the route's path, no more and no fewer.
- `query` may only use keys listed in the route. Numbers and booleans are sent as text. A value is at most 1,000 characters and has no control character.
- `body` is only for POST routes, may only use keys listed in the route and is at most 4,096 bytes as JSON.
- The result is `{ status, json }`. `json` is the parsed body, or `null` when the body is empty, not JSON (or nested deeper than 64 levels), the JSON value
  `null`, **or not served as `application/json`**. An answer that holds one of the account's secrets (8 characters or more) ends the run with
  `pluginFailed`.
- At most 20 calls per run, 1 MiB per answer and 20 seconds per call. Anything that breaks a rule ends the run with `pluginFailed`.

The host ends the run itself, and the script cannot catch it, when the status is:

| Status | The run ends as |
|---|---|
| 401 | sign-in required |
| 429 | rate limited |
| 5xx, a redirect or a transport error | unavailable |

Every other status (2xx, 403, 404, ...) reaches the script. Decide yourself what a 403 or a 404 means for your channel.

### `check(ctx)`

Called when the owner connects an account. Use one or a few calls to find out who the credential belongs to.

- Return `{ userId, userName }` when the account is accepted. `userId` is the stable id at the channel; Auditus stores a keyed hash of it.
- Return an explicit `null` when the channel does not accept the account (returning nothing, `undefined`, is a failed run, not "not accepted"): an unknown user, a refused token, a name that is invalid. The host then ends the run as "sign-in required"; a recording says `"result": null` for this.
- `userId` uses the characters `A-Za-z0-9._~:@!$+=-` (1 to 200, not `.` or `..`); `userName` is cleaned and cut to 100 characters, and is the `userId` when it comes out empty.
- Throw an error when your plugin cannot decide (an unexpected status). The run ends with `pluginFailed`.

### `read(ctx)`

Called on every poll. Return the new messages and the new state:

```ts
return { messages, state, complete };
```

| Field | Meaning |
|---|---|
| `messages` | the new messages for the owner, oldest first, at most `ctx.maxMessages`. Never return more: the surplus is lost, not delivered in the next run |
| `state` | a string of at most 2,000 characters that your next run receives as `ctx.state`; `null` keeps the stored one. The host stores it only after it stored the messages |
| `complete` | `true` when the run reached the end of what was available and the next run only looks for newer things; `false` when a limit cut work the run knew about or had begun, so Auditus should read again soon. Missing means `true`. Anything but a boolean fails the run |

The host also fails the run when `messages` is not an array, has more than 1,000 items or when the state is not a string of at most 2,000 characters.

Keep the state small and plan it. With 20 calls a run you often cannot read everything at once. Store what lets the next run continue
without reading the same thing again, and make sure no item is skipped when a run stops early. The Hacker News plugin shows a state
with one mark per watched item and a rotation.

### `readOne(ctx, id, conversation)`

Called to read one stored message again. `id` and `conversation` are exactly the values of the `Message` your script returned before;
`conversation` is `null` when the message had none. Nothing has to be split or parsed. Return the message, or `null` **only when the message is really gone** (or no longer
addressed to the owner). Anything else that is not a valid message (a malformed object, a missing or wrong field) counts as a failed run
(`pluginFailed`), not as "gone".

### A message

| Field | Meaning |
|---|---|
| `id`, `conversation?` | characters `A-Z a-z 0-9 . _ ~ : @ ! $ + = -`, at most 98 characters together. Stored as `id` or `conversation|id` |
| `kind` | `mention`, `reply` or `direct` |
| `senderName`, `senderAddress` | who wrote it (not empty) |
| `text` | plain text. HTML is your job, see below |
| `createdUtc` | when it was created, not later than `ctx.nowUtc`. The host accepts ISO 8601 UTC ending in `Z` (seconds and fractions optional) and still takes up to 5 minutes into the future; write `YYYY-MM-DDTHH:MM:SSZ` |
| `isBot` | true when you know the sender is a bot |

Only what is addressed to the owner is a message. Everything else is noise: leave it out. The host cleans and cuts every text with
its own rules (control characters removed, lone surrogates replaced; `senderName` cut to 80 characters, `senderAddress` to 255, `text` to
3,000, then trimmed) and drops what it cannot use: malformed messages, a repeat of a `conversation|id` it already has in this result,
messages older than `ctx.sinceUtc`, messages from the future and messages beyond `ctx.maxMessages` (the last one also sets `complete` to `false`).
A message the host drops is counted, so the dev tool shows it as a difference. A `read` result in which one of these happens is a plugin
that relies on the host's clean-up; fix the plugin instead. Mode (notify only or distill), preview, bot switch, backlog and
retention are applied by Auditus as for every chat source. A new plugin account starts in "notify only".

The `id` must be stable and unique. If one thing at the channel can change and should be reported again (a thread that gets a new
comment), put the change into the id, as the GitHub plugin does with the update time.

### `auditus.htmlToText(html)`

Turns HTML into plain text with the host's own tokenizer: tags are dropped and their text kept, a `p` start tag after some text starts a
paragraph (a blank line), `br` starts a line, `script` and `style` are skipped with what they hold, all HTML character references are
decoded (`&amp;`, `&#x27;`, `&hellip;` ...). It never renders anything and runs nothing. The input is cut at 100,000 characters; the result is
cleaned like every text and cut at 3,000 characters. What this function returns is what the recordings must expect.

## 6. Limits per run

| Limit | Value |
|---|---|
| route calls | 20 |
| size of one answer | 1 MiB |
| all answers of one run together | 4 MiB and 250,000 JSON values |
| script time (not counting the wait for the network) | 5 s |
| one route call (network) | 20 s |
| the whole run, network waits included | 120 s |
| script memory (counted as bytes the script allocates during the run, not as memory in use) | 64 MiB |
| recursion depth | 100 |
| regular expression time | 1 s |
| messages | 100 (and `ctx.maxMessages`) |
| state | 2,000 characters |
| query value | 1,000 characters |
| POST body | 4,096 bytes |
| one array, one string a built-in builds (`repeat`, `join`, `padStart` ...) | 100,000 items, 4 MiB |
| the value a script returns or passes to `ctx.call` | 16 levels, 10,000 items, 4 MiB |

Auditus runs at most **two plugin runs at once** in the whole process; further runs wait for a free place, and the wait counts as neither
script time nor wall time. A run that is stuck in one native call past its time limit is abandoned and its place is freed; while two
abandoned runs are still alive, new runs end as `pluginUnavailable` without running.

Strings longer than 256K characters are refused by `match`, `matchAll`, `normalize`, the case conversions (`toLowerCase`, `toUpperCase`, `toLocale...`), `encodeURI`, `encodeURIComponent` and `escape`: the run ends with `pluginFailed`.
`undefined` returned from `check`, `read` or `readOne` is a failed run too (return `null`, or a value of the documented shape).

There are no typed arrays, `ArrayBuffer`, `Proxy`, `WeakRef` or `Atomics`. A limit that is not a time limit ends the run with `pluginFailed`;
a script time, regular expression or wall-clock limit ends it with `pluginTimeLimit`.

## 7. Errors

An account shows one fixed code, never a text of the plugin:

| Code | Cause |
|---|---|
| `PluginMissing` | the plugin was removed or disabled |
| `PluginFailed` | the script threw, returned something malformed, called an undeclared route, broke a limit (memory, call count, value size) or made the 21st call |
| `PluginUnavailable` | the host got a transport error, a 5xx or a redirect |
| `PluginRateLimited` | the host got a 429 |
| `PluginTimeLimit` | the script used more than 5 s, a regular expression ran longer than 1 s, or the run took more than 120 s |

The account shows the code in PascalCase (`PluginFailed`); recordings and the replay use the same code in camelCase (`pluginFailed`). A 401 asks the owner to sign in again. When a run ends in any of these ways, the messages it found are lost and the state stays as it
was, so the next run repeats the work. Design for that: do not rely on a half-finished run.

Auditus never shows the text of a thrown error to the owner, and neither does the dev tool: the runner records only the plugin id, the
outcome and the **type name** of the exception (for example `JavaScriptException`), and the tool prints that line as "Host log" under a
difference or a failed live run. To find the cause, use `ctx.note` with short codes in the dev tool.

## 8. Recordings (replay tests)

A recording is a JSON file that plays one run without a network, an account or a secret. Put recordings in `recordings/`.
`CogiArt.Auditus.PluginKit/recording.schema.json` describes the format. `auditus-plugin run <plugin> --replay <file|folder>` plays them in
the **real sandbox of the server** (the same runner, the same limits, the same output rules); only the network is replaced by the recorded
answers. A recording therefore shows what Auditus would do, not what you hoped it would do.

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
| `state` or `stateJson` | the state the run starts with (used by `read` only); `stateJson` is a JSON value that the tool turns into compact JSON text |
| `nowUtc`, `sinceUtc`, `maxMessages` | the corresponding `ctx` values (`maxMessages` defaults to 100). `nowUtc` is the clock of the run. For `read` all three are used as written; `check` and `readOne` get the values the host gives them (section 5), so `sinceUtc` and `maxMessages` of such a recording do not matter |
| `callOrder` | `ordered` (default): the script must make exactly these calls in this order. `keyed`: any order, each call matched by route, path, query and body, each used once |
| `calls` | the expected route calls (`route`, `path`, `query`, `body` without any secret) and the `answer` (`status`, `json`) to give |
| `expect.result` | what the host keeps of the entry point's result, after its own clean-up (cut and cleaned texts, dropped messages). For `check`: `{ userId, userName }`, or `null` when the script returns `null`. For `read`, use `state` (the exact string) or `stateJson` (compared as JSON) |
| `expect.error` | instead of a result: `signInRequired`, `pluginRateLimited`, `pluginUnavailable`, `pluginFailed` or `pluginTimeLimit` |
| `expect.notes` | optional: the codes passed to `ctx.note`, in order. Not checked when absent |

The test fails when the script makes a call that is not in the recording (at that position, for `ordered`), when a listed call is never
made, when the result differs, or when the host drops a message the script returned. A call to a route that the manifest does not declare
or with a value that breaks a rule is stopped by the host before anything is sent: the run ends as `pluginFailed` and the tool says that
the run ended with `pluginFailed` (the log line under it names the type of the problem). A call that is well formed but not in the
recording ends the run as `pluginUnavailable` and the tool names the call it saw and the call it expected. A status of 401, 429, 5xx or a
redirect in an answer ends the run in the host exactly as it does for real; write the code you expect in `expect.error`. A `check` that ends
as `signInRequired` because of a recorded 401 and one that returns `null` are told apart, so write `expect.error` for the first and
`"result": null` for the second. An answer with `"json": null` (or none) is sent as an empty body; every other answer is sent as
`application/json`.

Write at least these recordings: a first run, a follow-up run that starts from the state of the first, an empty result, malformed or
foreign items in the answer, a 404, and one for every host-ended status. Recorded answers must come from the real channel's
documentation or from a real answer with the private parts removed.

`auditus-plugin run . --replay recordings/first-run.json` plays one recording, `--replay recordings` plays them all and prints PASS or FAIL
for each, with one sentence per difference (the exit code is 1 when there is any). `auditus-plugin run . --live read --set user=anna`
runs the real script against the real channel and prints the messages without storing anything. Secret fields come from the environment
variable `AUDITUS_PLUGIN_SECRET_<FIELD KEY IN CAPITALS>` or, when somebody can type, from a hidden prompt; giving a secret field as
`--set` is refused and the value is never printed (section 11).

## 9. Packing and signing

```
auditus-plugin pack .
auditus-plugin sign my-channel-1.0.0.zip --key signing-key.pem
```

`pack` runs the project's `npm run build` (type check and bundle), reads the result with the server's own package reader, and writes
`<id>-<version>.zip` into the current folder (`--out <folder>` chooses another). The ZIP is reproducible: entries sorted by name, no
folder entries, stored without compression, the fixed time 1980-01-01, CR LF turned into LF. The same sources give the same file and the
same SHA-256 on every machine, so a published hash can be checked against the source.
`sign` adds `signature.sig` and rewrites the ZIP in the same form. The signature (ECDSA P-256, SHA-256, DER encoded as in RFC 3279) covers the list of `name + "\n" + sha256 hex (lower case) + "\n"`, sorted by name (ordinal),
of every entry except `signature.sig`, so changing any file breaks it. The tool checks the signature with the public half of your key before it writes.
An unsigned plugin installs too, with a clear warning; a signature only says who published the package. Auditus shows a package as signed
only when its own publisher key is built in; **a build without that key shows every package as unsigned, also a signed one** (`deploy/auditus-plugin-signing.pub`; an empty file means no key).
**A build with that key refuses a package that is signed with any other key** (`signatureInvalid`). So do not sign a plugin of your own for
other people with your own key: hand it out unsigned. `sign` is for the publisher of an Auditus build.

The publisher key of Auditus itself is made once with `scripts/new-plugin-signing-key.ps1`. The private half exists only as the secret
`AUDITUS_PLUGIN_SIGNING_KEY` of the GitHub environment `auditus-plugin-signing` (runs of `main` only, each approved by the owner). The
workflow `plugin-sign` signs the packages in `CogiArt.Auditus.Plugins/packages/` and hands them over as an artifact with the updated
`index.json`; they are checked and committed by hand. `signed` in `index.json` says for each package whether it carries a signature.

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
- [ ] `auditus-plugin validate .` is clean and `auditus-plugin run . --replay recordings` passes with no difference.
- [ ] The README says what the plugin reads, which hosts it reaches, which credential it needs, what it cannot do, and, if you did not run it against the real service, says so.
- [ ] Translations exist for `de`, `en`, `fr`, `it` (or you accept the English fallback).
- [ ] You ran it against the real channel (`--live`) at least once with your own account.

## 11. The tool: commands, options and exit codes

`auditus-plugin` is one program with five commands. It uses the classes of the Auditus server (package reader, sandbox, guarded HTTP
client), so what it says is what the server will do.

| Command | What it does |
|---|---|
| `new <id>` | copies the template into a new folder `<id>` (here, or in `--out <folder>`) and sets the id in `manifest.json`. The folder must not exist; the id follows the id rule |
| `validate <folder\|zip>` | reads the package with the server's rules. A project folder is first turned into the same ZIP `pack` writes, from `dist/`. It prints the package, whether it is signed, what the owner enters, the fixed hosts (first), the server field, every route with GET or POST and the reason of each POST, and the honest limit; exit code 3 with the refusal word otherwise |
| `run <folder\|zip> --replay <file\|folder>` | plays recordings in the real sandbox, compares, prints PASS or FAIL and the differences |
| `run <folder\|zip> --live check\|read\|readOne` | runs against the real channel through the guarded client. `--set key=value` (repeatable) for the non-secret fields, `--since <days or time>` (default 7 days), `--max <n>`, `--state <text>`, `--id` and `--conversation` for `readOne`, `--account-id` and `--account-name` to skip the `check` that otherwise runs first. Nothing is stored. The report ends with the number of network calls of the run, and the full state of a `read` is printed so that you can pass it back with `--state` for the next run |
| `pack [folder]` | builds with npm and writes the reproducible ZIP (section 9) |
| `sign <zip> --key <pem file>` | adds the signature; `--out <file>` writes another file, the default replaces the input |

A package may be a project folder (its `dist/` is used; the tool warns when `dist/` differs from the sources, then run `npm run build`),
a folder that already holds a built package, or a ZIP file.

**Secrets.** A secret field is read from the environment variable `AUDITUS_PLUGIN_SECRET_<KEY>` (the field key in capitals), or typed at a
hidden prompt when a person can type. When nobody can type and the variable is missing, the tool stops with exit code 7 and never
prompts. A secret given as `--set` stops the tool with exit code 7 before anything is sent. No message and no log line contains a secret,
and an option that is not known is named without its value.

**Live runs are real.** The tool sends real requests, with your real credential when the plugin has one (a public channel needs none). Use
a read-only token. A live run counts against the channel's rate limits.

| Exit code | Meaning |
|---|---|
| 0 | ok |
| 1 | a recording differs from what the host does |
| 2 | wrong usage (command, option or value) |
| 3 | the server would refuse the package; the message gives its refusal word |
| 4 | the build failed (npm missing, packages not installed, type error, bundle error) |
| 5 | a live run ended with an error (sign-in required, rate limited, unavailable, time limit, failed) |
| 6 | a file or folder is missing or cannot be read or written |
| 7 | a secret problem: missing, or given on the command line |
| 8 | unexpected error |
