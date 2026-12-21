# GitHub plugin for CogiArt.Auditus

Reads the GitHub notifications that are addressed to you: you were mentioned, you were asked to review, you were assigned, or
something happened on a thread you started. It reads through the official REST API on the fixed host `api.github.com`, with GET
requests only, and never marks a notification as read.

**This plugin has not been run against a real GitHub account.** The recordings are built from the documented response schema, not
from recorded live answers, and the recordings and the code were checked only with a stand-in replay. Treat the first live run with care.

## Source of the field names

GitHub REST API documentation, "REST API endpoints for notifications": <https://docs.github.com/en/rest/activity/notifications>
(read on 2026-12-15). From that page the plugin uses:

- `GET /notifications` with the query parameters `all`, `since` (`YYYY-MM-DDTHH:MM:SSZ`), `per_page` (default and maximum 50) and `page`; the list is sorted by most recently updated first.
- `GET /notifications/threads/{thread_id}` for one thread.
- `GET /user` for the check (the page "Get the authenticated user" of the same REST reference; not re-read for this README).
- The thread fields `id`, `repository` (with `full_name`), `subject` (`title`, `url`, `latest_comment_url`, `type`), `reason`, `unread`, `updated_at`, `last_read_at`, `url`, `subscription_url`.
- The reasons `mention`, `team_mention`, `review_requested`, `assign`, `author`, `comment`, `subscribed`, `state_change`, `ci_activity`, `manual`, `invitation`, `security_alert` and others.
- The page states that these endpoints support a personal access token (classic) and need the `notifications` or `repo` scope; fine-grained tokens are not mentioned there.

## Settings

- **Personal access token (classic)**: create it under GitHub, Settings, Developer settings, Personal access tokens (classic), with the scope `notifications` only. It is stored encrypted by Auditus and never given to the plugin script; the host adds it as `Authorization: Bearer` to each request. A fine-grained token is not documented for this API and will probably not work.

## What becomes a message

| `reason` | Message kind | Notes |
|---|---|---|
| `mention` | `mention` | you were @mentioned |
| `review_requested` | `direct` | you, or a team you belong to, were asked to review; the two cannot be told apart in the list |
| `assign` | `direct` | you were assigned to the issue |
| `author` | `reply` | new activity on a thread you created |
| `team_mention` | not delivered | a team you belong to was mentioned |
| everything else (`comment`, `subscribed`, `state_change`, `ci_activity`, ...) | not delivered | |

A message has `conversation` = the thread id and `id` = the `updated_at` time of the notification, so a thread that is updated again
gives a new message. The text is `<subject type> in <owner/repo>: <title>`. The list holds neither the author nor the body of the
comment, so the sender is shown as the repository (`owner/repo`) and no comment text is delivered. Reading `latest_comment_url`
would need more routes and calls and is left out of version 1.

## How a run works

`GET /notifications?all=true&since=<state>&per_page=50&page=N`, page after page until a page has fewer than 50
threads, at most 20 pages (the host limit of 20 calls). `all=true` also lists threads you already read on GitHub. The query parameter `participating` is not used: the cited page does not say whether review requests and assignments count as participating, so the plugin selects by `reason` itself. The state is the newest `updated_at` seen in any thread, whatever its reason, so threads that are not
delivered are not listed again. The first run starts at `sinceUtc`. The list is sorted newest first, so when more than 1,000 threads
fall in the window, the oldest ones are skipped and `complete` is false.

`readOne` reads `GET /notifications/threads/{id}` for the thread id (the `conversation` argument; the `id` argument is the `updated_at` stamp of the stored message) and returns null when the thread is gone (404)
or no longer has one of the delivered reasons.

## Limits and open points

- Not run against a real account; see above.
- The host sends its own fixed headers. GitHub recommends `Accept: application/vnd.github+json` and an API version header; the manifest cannot add static headers (package format 1), so the plugin relies on the defaults.
- A 403 can mean a rate limit, a missing scope or a blocked token; the plugin cannot tell, so the check and the read fail with `pluginFailed` instead of treating it as a refused token. A 401 ends the run as "sign-in required".
- GitHub Enterprise Server is out of scope: the host is the fixed `api.github.com`.
- The notification list has a `Last-Modified` header and answers `304` when nothing changed; a plugin cannot send conditional headers in format 1, so every run costs one request even when nothing changed.

## Recordings

`first-run`, `follow-up-run`, `empty-result`, `malformed-items`, `not-found` (a 404 on the list fails the run), `two-pages`,
`message-cap`, `unauthorized` (401), `rate-limited` (429), `server-error` (502), `malformed-answer`, `check-*` and `read-one-*`.

## Build and test

```
npm ci
npm run build
auditus-plugin validate .
auditus-plugin run . --replay recordings/first-run.json
auditus-plugin pack .
```

There is no `--live` run of this plugin in the repository: it needs a token of a real account.
