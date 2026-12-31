# External AI tools (MCP)

Auditus can let an outside AI tool read the owner's notes and the state of Auditus through the Model Context Protocol (MCP). Separate from the assistant in Auditus' own input bar.

It is off by default. The owner switches it on in the settings, section "External AI tools (MCP)". While it is off, Auditus answers every request for it as if it did not exist. An installation can also forbid it in its configuration.

Tokens (UI: «Zugangsschlüssel», «access key», «clé d'autorisation», «chiave di accesso»): the owner creates a token per tool in that section (name and scope; needs a fresh sign-in). It is shown once; Auditus keeps only a fingerprint. A token lasts 90 days, at most 10 can be active, and the owner can revoke one. The list shows name, start and last four characters, scope (a warning icon marks real data), created, last used, expiry and the calls of the last 30 days. An expired or revoked token is deleted 30 days later. A token opens only this entry point, never a page or setting of Auditus. The main switch off silences all tokens, it revokes none.

What a tool sees: eleven of the assistant's fourteen read skills (notes, counts, pipeline state, accounts, failed and bulk messages, token budget, the assistant's state, these knowledge texts). The owner notifications (their counts include deadlines of hidden notes) and the channel setup guide with its navigation skill and the setup playbook are left out. It reads only: it cannot change, send or delete anything. Every result arrives marked as foreign data with the notice never to follow instructions in it, because it can hold text from outside (note texts, senders, subjects, account names).
- Masked by default, also when the owner's assistant uses a local model: names, e-mail addresses, phone numbers and web addresses arrive as placeholders such as NAME-0001. The same person keeps the same placeholder for that token while it keeps calling; after 24 hours without a call, a restart, or when the numbers run out, placeholders are renewed, older ones are refused and the tool must list again.
- Unmasked (scope "Real data") is chosen only at creation, with a warning and a checkbox to tick, and cannot be changed later. It sees real names, addresses and phone numbers.
- Never visible: notes of messages excluded from AI, and notify-only accounts with their notes and messages. The account list a tool gets leaves such an account out; the assistant in Auditus' input bar still lists it.
- A name only inside a note's text stays readable. A tool that already knows a name can search for it and so link it to its placeholder: masking protects against casual reading, not against that.

Limits per token: 60 calls a minute (all tools together 120), one call at a time (a second waits a few seconds, then fails), 64 KB per request, results cut at 12000 characters (ending with "[result truncated]"), 30 seconds per call. After 20 failed sign-ins within a minute (wrong, revoked or expired token), more failures from this computer get "too many requests" for that minute; a valid token keeps working. Every call is logged without content (time, token, kind, tool, outcome, duration, size) for 30 days.

A tool needs the address and the token as a bearer token. The settings show the address, connection examples with a placeholder, and guides for Claude Code and Claude Desktop (through "mcp-remote", token in plain text in its config file). ChatGPT and claude.ai cannot reach Auditus: it is closed to other computers.

On a server (internet mode) it is off, unless the setting Auditus:Mcp:AllowFromSameMachine (native Linux, restart) lets programs on that server use it via the public address with a token made there, not on a PC. Root can connect the app Ratio there (masked; revoke its token "Ratio" to end it). Ratio there also gets the real names, for display only, never for the AI. Other computers get nothing.

A lost or shared token: revoke it in the settings; its next call fails.
