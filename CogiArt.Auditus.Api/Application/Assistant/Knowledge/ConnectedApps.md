# Connected apps (shared AI providers)

Auditus can hand its AI providers to another CogiArt app, so the owner enters them only once. Auditus is the source; it never takes providers from another app.

Connecting: settings, section "AI", card "Connected apps". "Create code" asks for a fresh sign-in and is refused to a session signed in with a recovery code. The code is shown once, works once and lasts 10 minutes; the owner copies it into the other app. Whoever holds an unused code gets the providers with their keys, so it is for the owner's own app only.

What travels: every provider that is switched on and usable, with its name, address, API version, rank, its API key and its models with their switches, and the default model. A provider on an address of this computer or of a private network (an IP address of such a network, a single-word name, or a name ending in .local, .lan, .internal, .localhost or .home.arpa) is not sent; only its name goes along, so the other app can say what stayed here. An internal DNS name such as ai.company.example does not count as local: that provider is sent with its key. One exception: a connected app on the same computer, under the same user account, that was connected over a local address (127.0.0.1 or localhost) also gets the providers on that local address (127.0.0.1, localhost, ::1), for example a local Ollama. Both apps need a current version, and neither may run on a server. The data is sealed for that one app; nothing of notes or messages travels. A name list shared as described below holds only the terms the owner entered. The other app pulls changes itself and shows the providers read-only.

Speech settings and name list: a link gets them with the tick "Gemeinsame Einstellungen mitteilen" (share common settings). For a new code the tick is already set; the owner removes it to share only the providers. A connection that already exists gets it only when the owner sets it there, with a fresh sign-in. The name list can contain names of persons. With it the other app gets the speech settings that apply here (engine, spoken replies and voice, AI correction, smoothing, recognition model, recording pause) and the owner's own names of the name list, never a speech address or key. It takes a cloud service for recordings or text only after the owner agreed to it there. The tick can be taken away at any time.

The owner is warned at every new connection (security alert and sign-in log). The card lists the connected apps with when each last asked. Disconnecting needs an unrestricted session; the app drops its copy the next time it asks. The connected app can also disconnect itself; its entry then stays in the list as disconnected. It may already hold the keys: after a lost PC or an app the owner did not connect, also replace the keys at the providers.

While the IT locks the AI provider settings, no new code can be created (apps already connected keep receiving the providers); this is also the case on an installation that has no address another app could reach (neither a public address nor one on this computer). The other app needs https to reach Auditus, or runs on the same computer.

A reset of the sign-in on the server disconnects every connected app and drops a waiting code. "Sign out everywhere" and a password change end sign-ins and drop a waiting code only. Connected apps, tokens of AI tools, paired browsers and the notification bot stay. They are removed under "Settings": a connected app in its card in "AI", tokens in "External AI tools (MCP)", a paired browser in "Channel vault" under "Paired browsers", the bot in "Notifications".

If no security alert reaches the owner, the card says so under a new code.

The assistant cannot create a code, see it or disconnect an app.
