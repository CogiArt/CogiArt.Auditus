# Connected apps (shared AI providers)

Auditus can hand its AI providers to another CogiArt app, so the owner enters them only once. Auditus is the source; it never takes providers from another app.

Connecting: settings, section "AI", card "Connected apps". "Create code" asks for a fresh sign-in and is refused to a session signed in with a recovery code. The code is shown once, works once and lasts 10 minutes; the owner copies it into the other app. Whoever holds an unused code gets the providers with their keys, so it is for the owner's own app only.

What travels: every provider that is switched on and usable, with its name, address, API version, rank, its API key and its models with their switches, and the default model. A provider on an address of this computer or of a private network is not sent. The data is sealed for that one app; nothing of notes or messages travels. The other app pulls changes itself and shows the providers read-only.

The owner is warned at every new connection (security alert and sign-in log). The card lists the connected apps with when each last asked. Disconnecting needs an unrestricted session; the app drops its copy the next time it asks. It may already hold the keys: after a lost PC or an app the owner did not connect, also replace the keys at the providers.

While the IT locks the AI provider settings, no code can be created; this is also the case on an installation that has no address another app could reach (neither a public address nor one on this computer). The other app needs https to reach Auditus, or runs on the same computer.

The assistant cannot create a code, see it or disconnect an app.
