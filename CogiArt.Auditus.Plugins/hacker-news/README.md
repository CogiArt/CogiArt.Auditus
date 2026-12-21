# Hacker News (example) plugin for CogiArt.Auditus

**This plugin is an example.** Auditus already has a built-in Hacker News channel, and a plugin may not take the name of a built-in channel,
so this one is called "Hacker News (example)". It exists to be a runnable example that needs no account, no key and no sign-in: you can
run it, replay its recordings and read its source while you learn to write your own plugin. For real use, take the built-in channel.

Reads the direct replies of other people to your own Hacker News stories, comments and polls, with the same rules as the built-in
Hacker News reader of Auditus. It reads only what Hacker News shows to everybody, through the official read-only API
(`hacker-news.firebaseio.com`). There is no sign-in, no password and no cookie; it never votes, writes, replies or marks anything.

## What it reads

- Your user record (the list of your own item ids) and your own stories, comments and polls of the last 15 days, at most 30 of the newest.
- The direct replies to those items. A reply counts only when it is a live comment by someone else whose parent is the watched item.
  Your own replies, deleted and dead items, replies further down a thread and replies with an author name of an unusual shape are noise.
- The user name is case sensitive: `Pg` and `pg` are two accounts.

The only host this plugin may reach is `hacker-news.firebaseio.com`, with GET requests on two routes: `/v0/user/{user}.json` and `/v0/item/{id}.json`.

## Settings

- **User name**: your Hacker News user name, exactly as it is spelled there. The account needs at least one comment or story.

## How a run works (and why it differs from the built-in reader)

The host allows 20 calls per run; the built-in reader makes up to 92 requests per pass (1 user, 31 own items, 60 replies). The plugin
therefore spreads the work over several runs and keeps a small state (JSON, at most 2,000 characters, 30 items fit with room to spare):

- every run reads the user record (1 call);
- it examines new submissions (ids above `hi`) and walks down your history (ids below `lo`) until an item older than 15 days or 30 watched items, in rounds of at most 6 calls. After a round it reads the new replies of the items it found; when calls are left and the walk is not finished it does another round (up to 4), so that a first run with many own items and no replies on the newest ones still returns what it found instead of nothing;
- it refreshes at most 6 watched items, the ones whose replies were last read longest ago, and reads their new replies oldest first, at most 8 reply requests per item;
- for every watched item the state holds the highest reply id read (`mark`); there is no single global watermark, because a global one would skip the replies of items that were not visited in a run.

State shape: `{"v":1,"n":<run>,"hi":<id>,"lo":<id>,"d":0|1,"o":[[<item id>,<created seconds>,<mark>,<run last complete>],...]}`.

### Differences to the built-in reader

| Built-in reader | This plugin |
|---|---|
| Up to 92 requests per pass; all watched items are looked at every pass | At most 20 calls per run; at most 6 watched items are refreshed per run, so a new reply can wait several runs (worst case about 5 runs with 30 watched items) |
| One global watermark | One mark per watched item |
| First read: newest replies first, backlog boundary, counts the skipped ones | A first read spans several runs, oldest replies first inside an item; replies older than `sinceUtc` are read and dropped; the host applies backlog, mode and retention; no skipped count |
| Known external ids are skipped without a request | No known-id list; the marks prevent re-reading |
| The message subject is the story title or "Hacker News" | The script contract has no subject; the story title is not delivered |
| External id `reply:parent` | `conversation` = parent id, `id` = reply id (stored as `parent|reply`) |
| Item ids up to 18 digits | Item ids up to 15 digits (JavaScript numbers); larger ones are ignored |
| Answers up to 2 MiB | The script limit is 1 MiB per answer; the user record of an account with more than about 100,000 items would exceed it |
| Distinct error codes (user gone, unavailable, time limit) | `pluginFailed`, `pluginUnavailable`, `pluginRateLimited`, `pluginTimeLimit`; an unknown user fails with `pluginFailed` |
| A failure keeps what was read and the partial cursor | A run ended by the host (429, 5xx) loses its partial work; the next run repeats it |
| An unreadable reply holds the cursor | The same (the run fails), except that a deleted, null or noisy item is skipped |
| Replies ordered by id | Replies ordered by time, then id |
| The owner name is the stored account user id | The owner name is the field `user` of the settings; the host keeps the account id only as a keyed hash (design section 4) |
| Log of dropped author names | `ctx.note("nameDropped")` (dev runner only) |

## Recordings

`recordings/` holds replay tests built from the same shapes as the built-in reader's tests: `first-run`, `follow-up-run`,
`empty-result`, `malformed-items` (no time, bad author name, a story, a moved reply, dead, null, case, a future time),
`malformed-body` (an answer without a usable id), `not-found` (a 404 fails the run), `item-gone` (a null item and a deleted item), `budget-exhausted` (the 20 calls run out while items are still to refresh; `complete` is false), `busy-thread`, `history-walk` (12 own items walked in two rounds, `complete` is true), `history-walk-long` (24 own items, three rounds use the budget, `complete` is false), `rotation-1`
and `rotation-2` (the rotation trap: low reply ids under an item that was not visited), `full-watch-list` (worst case of the state size),
`check-*`, `read-one-*`, `rate-limited` and `server-error`.

The Hacker News API answers a missing item with `200` and the body `null`, not with 404. Like the built-in reader the plugin treats only that `null` as "gone"; every other status, a 404 included, fails the run and keeps the old state. The `404` recordings are synthetic (the real API does not send one). Like the built-in reader, a user record or an item whose `id` differs from the one asked for is not accepted.

## Build and test

```
npm ci
npm run build
auditus-plugin validate .
auditus-plugin run . --replay recordings/first-run.json
auditus-plugin run . --live          a real run against the API; needs your user name and nothing else
auditus-plugin pack .
```

## Not verified

The plugin was played against the recordings with a stand-in replay (Node), not with the .NET sandbox, and not against the live API in this
repository. `auditus.htmlToText` of the host may format some markup differently from the stand-in; recorded texts use simple markup only.
