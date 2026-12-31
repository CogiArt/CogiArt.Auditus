# Channel plugin safety (what a plugin is, installing and its errors: channel_plugins)

The install preview (nothing is stored until the owner confirms) shows: name, version, author as the package states it, whether it is signed, the addresses the plugin may call (a server the owner enters at the account is marked as such) and every request that uses POST (shown as «Anfragen, die Daten mitschicken»), each with the plugin's own reason, and the fields the account will ask for, each with the note whether the plugin sees the value. An update also names what is new: addresses, POST requests, a request that newly sends a key, a request that can carry more data. An older version than the installed one can be installed, with a warning. If the installed version changed since the preview, Auditus shows the preview again. The reason a package is refused is named (not a ZIP, too large, a manifest or program file that is not valid, a name that belongs to a built-in channel, an address that is not allowed, a signature that does not match, a package of type language).

How to judge it: Are the addresses the channel's own, and few? An address that has nothing to do with the channel is the warning sign: it is where read messages could go. Is each POST reason plausible for that service? Do you know who published it? Install plugins only from publishers you trust. Today every package shows as unsigned ("Unbekannter Herausgeber"), because this Auditus carries no publisher key; a signature would only say who published it, never what it does.

What protects the owner:
- The script runs in a closed environment inside Auditus: no files, no network of its own, no database, none of Auditus' keys, and only the time Auditus gives it.
- It can only call requests its package names. Auditus builds the address, checks it against the named addresses and sends it itself: HTTPS only, no redirect, no cookies, no proxy, never an address in a private network. Only GET, or POST with a JSON body of named fields.
- The key is inserted by Auditus into the request; the script never sees it. That holds only for secret fields: text and server fields are visible to the plugin, so never type a key into one. A key shorter than 8 characters is refused when the account is saved. When an answer contains the key, also escaped, percent-encoded or in Basic form, the run stops and the account shows PluginFailed.
- Limits per run: 20 requests, 1 MiB per answer, a few seconds of script time, at most two plugins at once. Every run starts fresh. Auditus cleans and cuts every message text itself; mode, preview, bot switch and retention work as for every chat source.

What does not protect:
- A plugin sees the messages of its channel; that is its job.
- It can pass on what it reads to the addresses it names, inside a path, a query or a POST body. Auditus cannot tell that from a normal request. This is why the preview lists the addresses.
- POST cannot be proven read-only; the reason is only the plugin's claim.
- Only the key itself and these three forms are recognised in an answer. A part of the key, or a key sent back otherwise changed (split, reversed, hashed, encoded another way), is not caught.
- The limits for memory and time are a strong brake, not a guarantee: the script runs inside Auditus itself, so a hostile plugin could slow Auditus down or stop it.
- A notify-only account keeps its messages from every model, but the plugin still reads them.
